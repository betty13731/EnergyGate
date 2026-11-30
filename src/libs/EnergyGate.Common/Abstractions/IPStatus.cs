using EnergyGate.Common.Enums;
using System.Diagnostics;
using System.Net.NetworkInformation;
namespace EnergyGate.Common.Abstractions
{
    /// <summary>Проверяет доступность узла сети с помощью ICMP-запросов.</summary>
    public static class NetExtensions
    {
        /// <summary>Выполняет одиночную проверку доступности IP-адреса.</summary>
        public static async Task<ObjectStatus> GetIPStatus(string ip)
        {
            var replyStatus = new ObjectStatus();
            replyStatus.Change(null, $"{ip} Status:");
            try
            {
                using var ping = new Ping();
                var pingReply = await ping.SendPingAsync(ip);
                replyStatus.Change(null, $"{replyStatus.Message}{pingReply.Status}");

                replyStatus.ObjStatus = pingReply.Status switch
                {
                    IPStatus.Success => Status.Success,
                    IPStatus.TimedOut => Status.TimedOut,
                    _ => Status.Failed,
                };

            }
            catch (Exception ex) when (ex is PingException or ArgumentException or InvalidOperationException)
            {
                replyStatus.Change(Status.Failed, $"{replyStatus.Message}{ex.Message}");
            }
            return replyStatus;
        }
        /// <summary>Повторяет проверку IP-адреса до успеха или истечения тайм-аута.</summary>
        public static async Task<ObjectStatus> GetIPStatusSuccess(string ip)
        {
            var replyStatus = new ObjectStatus();
            replyStatus.Change(null, $"{ip} Status:");

            var totalTimeout = TimeSpan.FromSeconds(60); // ← изменено на 10 сек
            var pingInterval = TimeSpan.FromSeconds(1);
            var stopwatch = Stopwatch.StartNew();

            using var ping = new Ping();

            while (stopwatch.Elapsed < totalTimeout)
            {
                try
                {
                    var remaining = totalTimeout - stopwatch.Elapsed;
                    var pingTimeout = (int)Math.Min(remaining.TotalMilliseconds, 5000);
                    var pingReply = await ping.SendPingAsync(ip, pingTimeout);

                    replyStatus.Change(null, $"{replyStatus.Message}{pingReply.Status}");

                    if (pingReply.Status == IPStatus.Success)
                    {
                        replyStatus.ObjStatus = Status.Success;
                        return replyStatus;
                    }

                    if (pingReply.Status == IPStatus.TimedOut)
                        replyStatus.ObjStatus = Status.TimedOut;
                }
                catch (Exception ex)
                {
                    replyStatus.Change(null, $"{replyStatus.Message}{ex.Message}");
                }

                var delay = TimeSpan.FromMilliseconds(200);
                if (stopwatch.Elapsed + delay < totalTimeout)
                    await Task.Delay(delay);
                else
                    break;
            }

            if (replyStatus.ObjStatus != Status.Success)
                replyStatus.ObjStatus = Status.TimedOut;

            return replyStatus;
        }
    }
}
