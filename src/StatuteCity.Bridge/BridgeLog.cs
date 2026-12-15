using System;
using System.Collections.Generic;
using System.Globalization;

namespace StatuteCity.Bridge
{
    /// <summary>Thread-safe ring buffer of log lines served by /log. Not part of the game state.</summary>
    public sealed class BridgeLog
    {
        private readonly object _gate = new object();
        private readonly string[] _lines;
        private long _count;

        /// <summary>Raised for every line (for example to forward to Debug.Log). Called outside the lock.</summary>
        public event Action<string> LineWritten;

        public BridgeLog(int capacity)
        {
            _lines = new string[capacity < 1 ? 1 : capacity];
        }

        public void Write(string message)
        {
            string line = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) + " " + message;
            lock (_gate)
            {
                _lines[_count % _lines.Length] = line;
                _count++;
            }
            Action<string> h = LineWritten;
            if (h != null)
            {
                try { h(line); } catch (Exception) { /* a faulty listener must not break the bridge */ }
            }
        }

        /// <summary>The last n lines, oldest first.</summary>
        public List<string> Tail(int n)
        {
            lock (_gate)
            {
                long available = _count < _lines.Length ? _count : _lines.Length;
                long take = n < available ? n : available;
                var result = new List<string>((int)take);
                for (long i = _count - take; i < _count; i++) result.Add(_lines[i % _lines.Length]);
                return result;
            }
        }
    }
}
