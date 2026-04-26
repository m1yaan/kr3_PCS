using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using pr3_PCS.Models;

namespace pr3_PCS.Services
{
    public class HttpServerService
    {
        private HttpListener? _listener;
        private CancellationTokenSource? _cts;
        private readonly MonitoringService _monitoring;
        private readonly List<MessageItem> _messages = new();
        private int _messageCounter;

        public bool IsRunning { get; private set; }
        public int Port { get; private set; }

        public event Action<string>? OnServerLog;

        private class MessageItem
        {
            public int Id { get; set; }
            public string Message { get; set; } = string.Empty;
            public DateTime ReceivedAt { get; set; }
        }

        public HttpServerService(MonitoringService monitoring)
        {
            _monitoring = monitoring;
        }
        public void Start(int port)
        {
            if (IsRunning) return;

            Port = port;
            _cts = new CancellationTokenSource();

            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add($"http://localhost:{port}/");
                _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
                _listener.Start();
                IsRunning = true;

                OnServerLog?.Invoke($"[СЕРВЕР] Запущен на порту {port}");

                Task.Run(() => ListenLoop(_cts.Token));
            }
            catch (Exception ex)
            {
                OnServerLog?.Invoke($"[СЕРВЕР] Ошибка запуска: {ex.Message}");
                Stop();
            }
        }
        public void Stop()
        {
            if (!IsRunning) return;

            IsRunning = false;
            _cts?.Cancel();

            try
            {
                _listener?.Stop();
                _listener?.Close();
            }
            catch { }

            OnServerLog?.Invoke("[СЕРВЕР] Остановлен");
        }
        private async Task ListenLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested && _listener?.IsListening == true)
            {
                HttpListenerContext? context = null;
                try
                {
                    context = await _listener.GetContextAsync().WaitAsync(token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (HttpListenerException)
                {
                    break;
                }

                if (context != null)
                {
                    var ctx = context;
                    _ = Task.Run(() => HandleRequest(ctx), token);
                }
            }
        }
        private void HandleRequest(HttpListenerContext context)
        {
            var request = context.Request;
            var response = context.Response;

            string method = request.HttpMethod;
            string url = request.Url?.ToString() ?? "/";
            string body;
            using (var reader = new StreamReader(request.InputStream, request.ContentEncoding))
            {
                body = reader.ReadToEnd();
            }
            string headers = string.Join("; ", request.Headers.AllKeys);
            _monitoring.LogRequest(method, url, headers, body, 200, "IN");

            string responseBody = "";
            int statusCode = 200;

            try
            {
                if (method == "GET")
                {
                    responseBody = HandleGet();
                }
                else if (method == "POST")
                {
                    responseBody = HandlePost(body);
                }
                else
                {
                    statusCode = 405;
                    responseBody = JsonSerializer.Serialize(new { error = "Метод не поддерживается" });
                }
            }
            catch (Exception ex)
            {
                statusCode = 500;
                responseBody = JsonSerializer.Serialize(new { error = ex.Message });
            }
            byte[] buffer = Encoding.UTF8.GetBytes(responseBody);
            response.StatusCode = statusCode;
            response.ContentType = "application/json; charset=utf-8";
            response.ContentLength64 = buffer.Length;
            response.OutputStream.Write(buffer, 0, buffer.Length);
            response.OutputStream.Close();

            OnServerLog?.Invoke($"[СЕРВЕР] {method} {url} → {statusCode}");
        }

        private string HandleGet()
        {
            var stats = _monitoring.Stats;
            var result = new
            {
                status = "running",
                uptime = stats.Uptime,
                totalRequests = stats.GetCount + stats.PostCount,
                getRequests = stats.GetCount,
                postRequests = stats.PostCount,
                messagesCount = _messages.Count
            };

            return JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        }

        private string HandlePost(string body)
        {
            try
            {
                var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(body);

                if (data != null && data.TryGetValue("message", out var messageElement))
                {
                    string messageText = messageElement.GetString() ?? "";
                    int id = Interlocked.Increment(ref _messageCounter);

                    _messages.Add(new MessageItem
                    {
                        Id = id,
                        Message = messageText,
                        ReceivedAt = DateTime.Now
                    });

                    var result = new { id, status = "saved" };
                    return JsonSerializer.Serialize(result);
                }

                return JsonSerializer.Serialize(new { error = "Поле 'message' не найдено" });
            }
            catch (JsonException)
            {
                return JsonSerializer.Serialize(new { error = "Некорректный JSON" });
            }
        }
    }
}