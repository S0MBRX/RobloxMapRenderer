using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Collections.Generic;

[DataContract]
public class MapPayload
{
    [DataMember] public int width = 4096;
    [DataMember] public int height = 4096;
    [DataMember] public MapColor background = new MapColor { r = 52, g = 104, b = 180 };
    [DataMember] public MapRect[] rects = new MapRect[0];
}

[DataContract]
public class OverlayPayload
{
    [DataMember] public int width = 4096;
    [DataMember] public int height = 4096;
    [DataMember] public MapColor background = new MapColor { r = 52, g = 104, b = 180 };
    [DataMember] public IslandPayload[] islands = new IslandPayload[0];
}

[DataContract]
public class IslandPayload
{
    [DataMember] public string name;
    [DataMember] public double x;
    [DataMember] public double y;
    [DataMember] public double w;
    [DataMember] public double h;
    [DataMember] public int pixelWidth;
    [DataMember] public int pixelHeight;
    [DataMember] public MapRect[] rects = new MapRect[0];
}

[DataContract]
public class MapColor
{
    [DataMember] public int r;
    [DataMember] public int g;
    [DataMember] public int b;
}

[DataContract]
public class MapRect
{
    [DataMember] public double x;
    [DataMember] public double y;
    [DataMember] public double w;
    [DataMember] public double h;
    [DataMember] public int r;
    [DataMember] public int g;
    [DataMember] public int b;
}

[DataContract]
public class ChunkPayload
{
    [DataMember] public string id;
    [DataMember] public int index;
    [DataMember] public int total;
    [DataMember] public string data;
}

[DataContract]
public class FinishPayload
{
    [DataMember] public string id;
}

public static class RobloxMapRenderer
{
    private const int Port = 38517;
    private static readonly Dictionary<string, StringBuilder> Uploads = new Dictionary<string, StringBuilder>();

    public static void Main()
    {
        try
        {
            Run();
        }
        catch (Exception ex)
        {
            Console.WriteLine("FATAL: " + ex);
            Console.WriteLine("Press Enter to close.");
            Console.ReadLine();
        }
    }

    private static void Run()
    {
        Console.Title = "Roblox Map Renderer";
        string appDir = AppDomain.CurrentDomain.BaseDirectory;
        string outputDir = Path.Combine(appDir, "roblox map");
        Directory.CreateDirectory(outputDir);
        string jsonPath = Path.Combine(outputDir, "map-overlays-export.json");

        var listener = new TcpListener(IPAddress.Parse("127.0.0.1"), Port);
        listener.Start();

        Console.WriteLine("Roblox Map Renderer");
        Console.WriteLine("-------------------");
        Console.WriteLine("Listening on: http://127.0.0.1:" + Port + "/map");
        Console.WriteLine("Output folder: " + outputDir);
        Console.WriteLine();
        Console.WriteLine("Leave this window open, run the Roblox command-bar script,");
        Console.WriteLine("then close this window when you are done.");
        Console.WriteLine();

        while (true)
        {
            TcpClient client = listener.AcceptTcpClient();
            try
            {
                HandleClient(client, outputDir, jsonPath);
            }
            catch (Exception ex)
            {
                Console.WriteLine("ERROR: " + ex.Message);
                try
                {
                    WriteResponse(client.GetStream(), 500, ex.ToString());
                }
                catch
                {
                }
                client.Close();
            }
        }
    }

    private static void HandleClient(TcpClient client, string outputDir, string jsonPath)
    {
        using (client)
        {
            NetworkStream stream = client.GetStream();
            byte[] headerBytes = ReadHeaders(stream);
            string headers = Encoding.ASCII.GetString(headerBytes);
            string[] lines = headers.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string requestLine = lines.Length > 0 ? lines[0] : "";
            int contentLength = GetContentLength(lines);
            Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " Receiving map data...");

            string path = GetRequestPath(requestLine);
            if (!requestLine.StartsWith("POST "))
            {
                WriteResponse(stream, 404, "POST only\n");
                return;
            }

            if (headers.IndexOf("Expect: 100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                byte[] continueBytes = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                stream.Write(continueBytes, 0, continueBytes.Length);
            }

            byte[] body = ReadExactly(stream, contentLength);
            string json = Encoding.UTF8.GetString(body);

            if (path == "/begin")
            {
                string uploadId = DateTime.Now.Ticks.ToString();
                Uploads[uploadId] = new StringBuilder();
                Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " Started chunked upload " + uploadId);
                WriteResponse(stream, 200, uploadId + "\n");
                return;
            }

            if (path == "/chunk")
            {
                ChunkPayload chunk = ReadJson<ChunkPayload>(json);
                if (chunk == null || string.IsNullOrEmpty(chunk.id) || !Uploads.ContainsKey(chunk.id))
                {
                    WriteResponse(stream, 400, "Unknown chunk upload id\n");
                    return;
                }

                Uploads[chunk.id].Append(chunk.data ?? "");
                Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " Received chunk " + chunk.index + "/" + chunk.total);
                WriteResponse(stream, 200, "OK\n");
                return;
            }

            if (path == "/finish")
            {
                FinishPayload finish = ReadJson<FinishPayload>(json);
                if (finish == null || string.IsNullOrEmpty(finish.id) || !Uploads.ContainsKey(finish.id))
                {
                    WriteResponse(stream, 400, "Unknown finish upload id\n");
                    return;
                }

                json = Uploads[finish.id].ToString();
                Uploads.Remove(finish.id);
                Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " Finishing chunked upload " + finish.id);
            }
            else if (path != "/map")
            {
                WriteResponse(stream, 404, "POST /map, /begin, /chunk, or /finish only\n");
                return;
            }

            File.WriteAllText(jsonPath, json, Encoding.UTF8);

            OverlayPayload payload = ReadJson<OverlayPayload>(json);

            if (payload.width <= 0) payload.width = 4096;
            if (payload.height <= 0) payload.height = 4096;
            if (payload.background == null) payload.background = new MapColor { r = 52, g = 104, b = 180 };
            if (payload.islands == null) payload.islands = new IslandPayload[0];

            string runDir = GetAvailableDirectory(outputDir, "map-overlays");
            Directory.CreateDirectory(runDir);
            int rectCount = RenderOverlayPngs(payload, runDir);

            string message = "Wrote " + payload.islands.Length + " overlay PNGs to " + runDir +
                             " from " + rectCount + " rects\n";
            Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " " + message.Trim());
            WriteResponse(stream, 200, message);
        }
    }

    private static byte[] ReadHeaders(NetworkStream stream)
    {
        using (var ms = new MemoryStream())
        {
            int matched = 0;
            byte[] marker = new byte[] { 13, 10, 13, 10 };

            while (true)
            {
                int value = stream.ReadByte();
                if (value < 0) break;

                byte b = (byte)value;
                ms.WriteByte(b);

                if (b == marker[matched])
                {
                    matched++;
                    if (matched == marker.Length) break;
                }
                else
                {
                    matched = b == marker[0] ? 1 : 0;
                }
            }

            return ms.ToArray();
        }
    }

    private static int GetContentLength(string[] headerLines)
    {
        foreach (string line in headerLines)
        {
            int colon = line.IndexOf(':');
            if (colon <= 0) continue;

            string name = line.Substring(0, colon).Trim();
            if (!name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)) continue;

            int length;
            if (int.TryParse(line.Substring(colon + 1).Trim(), out length))
            {
                return length;
            }
        }

        return 0;
    }

    private static string GetRequestPath(string requestLine)
    {
        string[] parts = requestLine.Split(' ');
        if (parts.Length >= 2)
        {
            return parts[1].TrimEnd('/');
        }

        return "";
    }

    private static T ReadJson<T>(string json)
    {
        var serializer = new DataContractJsonSerializer(typeof(T));
        using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
        {
            return (T)serializer.ReadObject(ms);
        }
    }

    private static byte[] ReadExactly(NetworkStream stream, int length)
    {
        byte[] buffer = new byte[length];
        int offset = 0;

        while (offset < length)
        {
            int read = stream.Read(buffer, offset, length - offset);
            if (read <= 0) break;
            offset += read;
        }

        return buffer;
    }

    private static int RenderOverlayPngs(OverlayPayload payload, string runDir)
    {
        var layout = new StringBuilder();
        layout.AppendLine("{");
        layout.AppendLine("  \"width\": " + payload.width + ",");
        layout.AppendLine("  \"height\": " + payload.height + ",");
        layout.AppendLine("  \"background\": { \"r\": " + payload.background.r + ", \"g\": " + payload.background.g + ", \"b\": " + payload.background.b + " },");
        layout.AppendLine("  \"islands\": [");

        int totalRects = 0;
        for (int i = 0; i < payload.islands.Length; i++)
        {
            IslandPayload island = payload.islands[i];
            if (island == null) continue;
            if (island.rects == null) island.rects = new MapRect[0];
            if (island.pixelWidth <= 0) island.pixelWidth = 1024;
            if (island.pixelHeight <= 0) island.pixelHeight = 1024;

            string fileName = (i + 1).ToString("000") + "-" + SafeFileName(island.name) + ".png";
            string pngPath = Path.Combine(runDir, fileName);
            RenderTransparentPng(island, pngPath);
            totalRects += island.rects.Length;

            if (i > 0) layout.AppendLine(",");
            layout.Append("    { \"name\": \"").Append(JsonEscape(island.name)).Append("\", ");
            layout.Append("\"file\": \"").Append(JsonEscape(fileName)).Append("\", ");
            layout.Append("\"x\": ").Append(Invariant(island.x)).Append(", ");
            layout.Append("\"y\": ").Append(Invariant(island.y)).Append(", ");
            layout.Append("\"w\": ").Append(Invariant(island.w)).Append(", ");
            layout.Append("\"h\": ").Append(Invariant(island.h)).Append(", ");
            layout.Append("\"pixelWidth\": ").Append(island.pixelWidth).Append(", ");
            layout.Append("\"pixelHeight\": ").Append(island.pixelHeight).Append(" }");

            Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " Wrote " + fileName + " (" + island.rects.Length + " rects)");
        }

        layout.AppendLine();
        layout.AppendLine("  ]");
        layout.AppendLine("}");
        File.WriteAllText(Path.Combine(runDir, "map-layout.json"), layout.ToString(), Encoding.UTF8);

        return totalRects;
    }

    private static void RenderTransparentPng(IslandPayload island, string pngPath)
    {
        using (var bitmap = new Bitmap(island.pixelWidth, island.pixelHeight, PixelFormat.Format32bppArgb))
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.CompositingQuality = CompositingQuality.HighSpeed;
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;

            graphics.Clear(Color.Transparent);

            foreach (MapRect rect in island.rects)
            {
                int x0 = Clamp((int)Math.Floor(rect.x * island.pixelWidth), 0, island.pixelWidth);
                int y0 = Clamp((int)Math.Floor(rect.y * island.pixelHeight), 0, island.pixelHeight);
                int x1 = Clamp((int)Math.Ceiling((rect.x + rect.w) * island.pixelWidth), 0, island.pixelWidth);
                int y1 = Clamp((int)Math.Ceiling((rect.y + rect.h) * island.pixelHeight), 0, island.pixelHeight);
                int width = x1 - x0;
                int height = y1 - y0;

                if (width <= 0 || height <= 0)
                {
                    continue;
                }

                using (var brush = new SolidBrush(ToColor(rect.r, rect.g, rect.b)))
                {
                    graphics.FillRectangle(brush, x0, y0, width, height);
                }
            }

            bitmap.Save(pngPath, ImageFormat.Png);
        }
    }

    private static string GetAvailableDirectory(string outputDir, string baseName)
    {
        string firstPath = Path.Combine(outputDir, baseName);
        if (!Directory.Exists(firstPath))
        {
            return firstPath;
        }

        for (int index = 1; index < 10000; index++)
        {
            string candidate = Path.Combine(outputDir, baseName + " (" + index + ")");
            if (!Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return Path.Combine(outputDir, baseName + " " + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
    }

    private static string SafeFileName(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "MapPoint";

        foreach (char c in Path.GetInvalidFileNameChars())
        {
            value = value.Replace(c, '_');
        }

        value = value.Replace(' ', '_');
        if (value.Length > 80) value = value.Substring(0, 80);
        return value;
    }

    private static string JsonEscape(string value)
    {
        if (value == null) return "";
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    private static string Invariant(double value)
    {
        return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static Color ToColor(int r, int g, int b)
    {
        return Color.FromArgb(255, Clamp(r, 0, 255), Clamp(g, 0, 255), Clamp(b, 0, 255));
    }

    private static int Clamp(int value, int min, int max)
    {
        if (value < min) return min;
        if (value > max) return max;
        return value;
    }

    private static void WriteResponse(NetworkStream stream, int statusCode, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        string statusText = statusCode == 200 ? "OK" : statusCode == 404 ? "Not Found" : "Error";
        string headers = "HTTP/1.1 " + statusCode + " " + statusText + "\r\n" +
                         "Content-Type: text/plain; charset=utf-8\r\n" +
                         "Content-Length: " + bytes.Length + "\r\n" +
                         "Connection: close\r\n\r\n";
        byte[] headerBytes = Encoding.ASCII.GetBytes(headers);
        stream.Write(headerBytes, 0, headerBytes.Length);
        stream.Write(bytes, 0, bytes.Length);
    }
}
