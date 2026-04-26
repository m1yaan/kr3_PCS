using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using pr3_PCS.Models;

namespace pr3_PCS.Services
{
    public class MonitoringService
    {
        private readonly ObservableCollection<LogEntry> _logs = new();
        private readonly RequestStats _stats = new();
        private readonly object _lock = new();
        private readonly string _logFilePath;

        public ObservableCollection<LogEntry> Logs => _logs;
        public RequestStats Stats => _stats;
        public event Action? OnLogUpdated;

        public MonitoringService(string logFilePath = "logs.txt")
        {
            _logFilePath = logFilePath;
            _stats.ServerStartTime = DateTime.Now;
        }

        public void LogRequest(string method, string url, string headers, string body, int statusCode, string direction)
        {
            var entry = new LogEntry
            {
                Timestamp = DateTime.Now,
                Method = method,
                Url = url,
                Headers = headers,
                Body = body,
                StatusCode = statusCode,
                Direction = direction
            };

            lock (_lock)
            {
                _logs.Insert(0, entry);
                if (method == "GET") _stats.GetCount++;
                else if (method == "POST") _stats.PostCount++;
                string minuteKey = DateTime.Now.ToString("HH:mm");
                if (!_stats.RequestsPerMinute.ContainsKey(minuteKey))
                    _stats.RequestsPerMinute[minuteKey] = 0;
                _stats.RequestsPerMinute[minuteKey]++;
                string hourKey = DateTime.Now.ToString("HH:00");
                if (!_stats.RequestsPerHour.ContainsKey(hourKey))
                    _stats.RequestsPerHour[hourKey] = 0;
                _stats.RequestsPerHour[hourKey]++;
                File.AppendAllText(_logFilePath, $"[{entry.Timestamp:yyyy-MM-dd HH:mm:ss}] {direction} {method} {url} → {statusCode}{Environment.NewLine}");
            }

            OnLogUpdated?.Invoke();
        }

        public void LogResponse(string method, string url, int statusCode, string body)
        {
            LogRequest(method, url, string.Empty, body, statusCode, "OUT");
        }

        public List<LogEntry> FilterLogs(string? methodFilter, int? statusFilter)
        {
            lock (_lock)
            {
                var query = _logs.AsEnumerable();

                if (!string.IsNullOrEmpty(methodFilter) && methodFilter != "Все")
                    query = query.Where(l => l.Method == methodFilter);

                if (statusFilter.HasValue)
                    query = query.Where(l => l.StatusCode == statusFilter.Value);

                return query.ToList();
            }
        }
        public void SaveLogsToFile()
        {
            lock (_lock)
            {
                File.WriteAllLines(_logFilePath, _logs.Select(l => l.ToString()));
            }
        }
    }
}