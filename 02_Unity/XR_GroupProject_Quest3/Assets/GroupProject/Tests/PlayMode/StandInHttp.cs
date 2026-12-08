using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace XRE.GroupProject.Tests
{
    // A stand-in for one of the services' HTTP addresses, on a spare port of this machine
    public sealed class StandInHttp : IDisposable
    {
        public struct Reply
        {
            public int Status;
            public string Type;
            public byte[] Body;
            public string Headers;

            public static Reply Json(string json) => new Reply { Status = 200, Type = "application/json", Body = Encoding.UTF8.GetBytes(json) };
            public static Reply Png(byte[] png, string headers = "") => new Reply { Status = 200, Type = "image/png", Body = png, Headers = headers };
            public static Reply NotFound => new Reply { Status = 404, Type = "text/plain", Body = Encoding.ASCII.GetBytes("not here") };
        }

        readonly TcpListener listener;
        readonly Thread thread;
        readonly Func<string, Reply> answer;
        volatile bool running = true;
        int answers;

        public int Port { get; }
        public string Address => "http://127.0.0.1:" + Port;
        public int Answers => answers;

        public StandInHttp(Func<string, Reply> answer, string name)
        {
            this.answer = answer;
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            thread = new Thread(Run) { IsBackground = true, Name = name };
            thread.Start();
        }

        void Run()
        {
            while (running)
            {
                try
                {
                    if (!listener.Pending())
                    {
                        Thread.Sleep(2);
                        continue;
                    }
                    using (var client = listener.AcceptTcpClient())
                    using (var stream = client.GetStream())
                    {
                        stream.ReadTimeout = 1000;
                        var buffer = new byte[8192];
                        int got = 0;
                        string head = "";
                        while (got < buffer.Length)
                        {
                            int n = stream.Read(buffer, got, buffer.Length - got);
                            if (n <= 0) break;
                            got += n;
                            head = Encoding.ASCII.GetString(buffer, 0, got);
                            if (head.Contains("\r\n\r\n")) break;
                        }
                        string line = head.Split(new[] { "\r\n" }, StringSplitOptions.None)[0];
                        string[] parts = line.Split(' ');
                        var reply = parts.Length >= 2 ? answer(parts[1]) : Reply.NotFound;
                        var body = reply.Body ?? new byte[0];
                        string words = reply.Status == 200 ? "OK" : "Not Found";
                        var top = Encoding.ASCII.GetBytes($"HTTP/1.1 {reply.Status} {words}\r\nContent-Type: {reply.Type}\r\nContent-Length: {body.Length}\r\n{reply.Headers ?? ""}Connection: close\r\n\r\n");
                        stream.Write(top, 0, top.Length);
                        stream.Write(body, 0, body.Length);
                        stream.Flush();
                        Interlocked.Increment(ref answers);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        public void Dispose()
        {
            running = false;
            try { listener.Stop(); } catch (Exception) { }
            thread.Join(1000);
        }
    }
}
