using System;

namespace pr3_PCS.Models
{
    public class LogEntry
    {
        public DateTime Timestamp { get; set; }
        public string Method { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Headers { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public int StatusCode { get; set; }
        public string Direction { get; set; } = string.Empty;

        public override string ToString()
        {
            return $"[{Timestamp:HH:mm:ss}] {Direction} {Method} {Url} → {StatusCode}";
        }
    }
}