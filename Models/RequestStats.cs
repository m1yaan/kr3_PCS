using System;
using System.Collections.Generic;

namespace pr3_PCS.Models
{
    public class RequestStats
    {
        public int GetCount { get; set; }
        public int PostCount { get; set; }
        public double AverageProcessingTimeMs { get; set; }
        public DateTime ServerStartTime { get; set; }
        public string Uptime => (DateTime.Now - ServerStartTime).ToString(@"hh\:mm\:ss");
        public Dictionary<string, int> RequestsPerMinute { get; set; } = new();
        public Dictionary<string, int> RequestsPerHour { get; set; } = new();
    }
}