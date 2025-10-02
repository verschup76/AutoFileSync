#nullable enable
using System;

namespace AutoFileSync {
    public interface IAutoFileSyncLogger {
        void Info(string message);
        void Error(string message, Exception? ex = null);
    }

    // Simple adapter if you already have a logger; wire this to your existing logger.
    public sealed class TraceLogger : IAutoFileSyncLogger {
        public void Info(string message) => System.Diagnostics.Trace.WriteLine("[INFO] " + message);
        public void Error(string message, Exception? ex = null) =>
            System.Diagnostics.Trace.WriteLine("[ERROR] " + message + (ex != null ? " :: " + ex : ""));
    }
}
