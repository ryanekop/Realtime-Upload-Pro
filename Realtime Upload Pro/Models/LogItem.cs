using System;

namespace Realtime_Upload_Pro.Models
{
    public class LogItem
    {
        public string Message { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public string Icon { get; set; } = "Info"; // "Info", "Error", "Success", "Upload"
        
        public string FormattedTimestamp => Timestamp.ToString("HH:mm:ss");
        
        public string EmojiIcon => Icon switch
        {
            "Success" => "✅",
            "Error" => "❌",
            "Upload" => "📤",
            "Info" => "ℹ️",
            _ => "📌"
        };
    }
}
