using System.Collections.Concurrent;

namespace SV22T1080045.Shop.Services
{
    /// <summary>
    /// Rate-limit theo khóa (thường là IP) dùng sliding window trong bộ nhớ
    /// tiến trình. Dùng chung cho các endpoint nhạy cảm (gửi OTP...).
    /// </summary>
    public static class IpRateLimiter
    {
        private static readonly ConcurrentDictionary<string, Queue<DateTime>> Attempts = new();

        /// <summary>
        /// Trả về true nếu request được phép (và đã ghi nhận), false nếu vượt
        /// giới hạn `limit` lần trong `window`.
        /// </summary>
        public static bool TryAcquire(string key, int limit, TimeSpan window)
        {
            var now = DateTime.UtcNow;
            var queue = Attempts.GetOrAdd(key, _ => new Queue<DateTime>());
            lock (queue)
            {
                while (queue.Count > 0 && now - queue.Peek() > window)
                    queue.Dequeue();
                if (queue.Count >= limit)
                    return false;
                queue.Enqueue(now);
                return true;
            }
        }
    }
}
