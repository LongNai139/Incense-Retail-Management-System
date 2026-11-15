using Microsoft.Extensions.Logging;
using System.Text;

namespace SV22T1080045.Shop.Admin.Extensions.FileLogger
{
    public class FileLogger : ILogger
    {
        // Giữ nguyên hành vi cũ: gốc ghi log là thư mục làm việc hiện tại
        // (tham số filePath của constructor trước đây cũng không được dùng).
        private readonly string _rootPath = Directory.GetCurrentDirectory();

        // Lock chỉ chặn tranh chấp TRONG cùng một process.
        private static readonly object _lock = new();

        public FileLogger(string filePath)
        {
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel) || formatter == null)
                return;

            try
            {
                var now = DateTime.Now;
                var n = Environment.NewLine;

                var text = new StringBuilder();
                text.Append(logLevel).Append(": ").Append(now).Append(' ')
                    .Append(formatter(state, exception)).Append(n);

                if (exception != null)
                {
                    text.Append(n).Append(exception.GetType()).Append(": ").Append(exception.Message)
                        .Append(n).Append(exception.StackTrace).Append(n);
                }

                // Đặt log ngoài wwwroot để không bị phục vụ như file tĩnh qua URL.
                var folder = Path.Combine(_rootPath, "App_Data", "Logs",
                    logLevel.ToString(), now.ToString("yyyy"), now.ToString("MM"));
                var file = Path.Combine(folder, now.ToString("dd") + ".txt");

                WriteWithRetry(folder, file, text.ToString());
            }
            catch
            {
                // Ghi log hỏng không bao giờ được làm hỏng request đang chạy.
            }
        }

        private static void WriteWithRetry(string folder, string file, string text)
        {
            const int maxAttempts = 5;

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    lock (_lock)
                    {
                        Directory.CreateDirectory(folder);

                        // FileMode.Append tự tạo file nếu chưa có (bỏ File.Create cũ, vì File.Create
                        // giữ file ở chế độ độc quyền một lúc). FileShare.ReadWrite cho phép
                        // process khác cùng mở file.
                        using var fs = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                        using var sw = new StreamWriter(fs, new UTF8Encoding(false));
                        sw.Write(text);
                    }
                    return;
                }
                catch (IOException) when (attempt < maxAttempts)
                {
                    // File đang bị process khác giữ: chờ rồi thử lại (ngủ bên ngoài lock).
                    Thread.Sleep(25 * attempt);
                }
            }
        }
    }
}