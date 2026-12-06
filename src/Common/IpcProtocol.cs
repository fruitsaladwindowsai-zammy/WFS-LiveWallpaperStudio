using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace WfsLiveWallpaper.Common
{
    /// <summary>
    /// Lightweight single-line JSON over Named Pipes (with 127.0.0.1 TCP fallback) for WfsStudio <-> WFS-LiveWallpaper IPC.
    /// </summary>
    public static class IpcProtocol
    {
        public const string DefaultPipeName = "WfsLiveWallpaperEngine_v1";
        public const int DefaultTcpPort = 47921;

        public static string PipeName
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("WFS_PIPE_NAME");
                return string.IsNullOrEmpty(env) ? DefaultPipeName : env;
            }
        }

        public static int TcpPort
        {
            get
            {
                int p;
                string env = Environment.GetEnvironmentVariable("WFS_IPC_PORT");
                if (!string.IsNullOrEmpty(env) && int.TryParse(env, out p) && p > 0) return p;
                return DefaultTcpPort;
            }
        }

        public static Dictionary<string, object> SendCommand(
            string cmd,
            Dictionary<string, object> payload = null,
            int timeoutMs = 1500)
        {
            var req = payload != null
                ? new Dictionary<string, object>(payload)
                : new Dictionary<string, object>();
            req["cmd"] = cmd;
            string reqJson = MiniJson.Serialize(req, false);

            Exception pipeErr = null;
            try
            {
                using (var client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut))
                {
                    client.Connect(Math.Min(timeoutMs, 350));
                    using (var writer = new StreamWriter(client, new UTF8Encoding(false), 1024, true))
                    using (var reader = new StreamReader(client, Encoding.UTF8, false, 1024, true))
                    {
                        writer.AutoFlush = true;
                        writer.WriteLine(reqJson);
                        string line = reader.ReadLine();
                        if (string.IsNullOrEmpty(line))
                            return new Dictionary<string, object> { { "ok", false }, { "error", "Empty response" } };
                        return MiniJson.DeserializeObject(line)
                            ?? new Dictionary<string, object> { { "ok", false }, { "error", "Invalid JSON" } };
                    }
                }
            }
            catch (Exception ex)
            {
                pipeErr = ex;
            }

            // Loopback TCP fallback
            using (var tcp = new TcpClient())
            {
                var ar = tcp.BeginConnect("127.0.0.1", TcpPort, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(Math.Min(timeoutMs, 450)))
                {
                    throw pipeErr ?? new TimeoutException("IPC connect timed out.");
                }
                tcp.EndConnect(ar);
                tcp.ReceiveTimeout = timeoutMs;
                tcp.SendTimeout = timeoutMs;
                using (var ns = tcp.GetStream())
                using (var writer = new StreamWriter(ns, new UTF8Encoding(false), 1024, true))
                using (var reader = new StreamReader(ns, Encoding.UTF8, false, 1024, true))
                {
                    writer.AutoFlush = true;
                    writer.WriteLine(reqJson);
                    string line = reader.ReadLine();
                    if (string.IsNullOrEmpty(line))
                        return new Dictionary<string, object> { { "ok", false }, { "error", "Empty response" } };
                    return MiniJson.DeserializeObject(line)
                        ?? new Dictionary<string, object> { { "ok", false }, { "error", "Invalid JSON" } };
                }
            }
        }

        public static bool IsEngineRunning()
        {
            try
            {
                var resp = SendCommand("ping", null, 350);
                return MiniJson.GetBool(resp, "ok", false);
            }
            catch
            {
                return false;
            }
        }
    }

    public sealed class IpcServer : IDisposable
    {
        private readonly Func<Dictionary<string, object>, Dictionary<string, object>> _handler;
        private readonly string _pipeName;
        private readonly ManualResetEvent _readyEvent = new ManualResetEvent(false);
        private volatile bool _running;
        private Thread _thread;

        public IpcServer(Func<Dictionary<string, object>, Dictionary<string, object>> handler, string pipeName = null)
        {
            _handler = handler;
            _pipeName = string.IsNullOrEmpty(pipeName) ? IpcProtocol.PipeName : pipeName;
        }

        public void Start()
        {
            if (_running) return;
            _running = true;
            _readyEvent.Reset();
            _thread = new Thread(ListenLoop)
            {
                IsBackground = true,
                Name = "WfsIpcServer"
            };
            _thread.Start();
            _readyEvent.WaitOne(1000);
        }

        private void ListenLoop()
        {
            while (_running)
            {
                NamedPipeServerStream server = null;
                try
                {
                    server = new NamedPipeServerStream(
                        _pipeName,
                        PipeDirection.InOut,
                        4,
                        PipeTransmissionMode.Byte,
                        PipeOptions.None);

                    _readyEvent.Set();
                    server.WaitForConnection();
                    if (!_running)
                    {
                        server.Dispose();
                        break;
                    }

                    // Handle client inline or on ThreadPool; keep server responsive.
                    var captured = server;
                    server = null;
                    ThreadPool.QueueUserWorkItem(_ => HandleClient(captured));
                }
                catch
                {
                    if (server != null) try { server.Dispose(); } catch { }
                    if (_running) Thread.Sleep(100);
                }
            }
        }

        private void HandleClient(NamedPipeServerStream stream)
        {
            using (stream)
            {
                try
                {
                    using (var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, true))
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true))
                    {
                        writer.AutoFlush = true;
                        string line = reader.ReadLine();
                        Dictionary<string, object> resp;
                        if (string.IsNullOrEmpty(line))
                        {
                            resp = new Dictionary<string, object> { { "ok", false }, { "error", "Empty request" } };
                        }
                        else
                        {
                            var req = MiniJson.DeserializeObject(line);
                            resp = _handler(req ?? new Dictionary<string, object>());
                        }
                        writer.WriteLine(MiniJson.Serialize(resp, false));
                    }
                }
                catch { }
            }
        }

        public void Dispose()
        {
            _running = false;
            try
            {
                // Unblock WaitForConnection cleanly
                using (var wake = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut))
                {
                    wake.Connect(150);
                }
            }
            catch { }
        }
    }
}
