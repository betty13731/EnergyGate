using System.Net.NetworkInformation;
using EnergyGate.Common.Enums;
namespace EnergyGate.Common.Abstractions
{
    public static class NetExtensions
    {
        public static async Task<ObjectStatus> GetIPStatus(string ip)
        {
            var replyStatus = new ObjectStatus();
            replyStatus.Change(null, $"{ip} Status:");
            try
            {
                var ping = new Ping();
                var pingReply = await ping.SendPingAsync(ip);
                replyStatus.Change(null, $"{replyStatus.Message}{pingReply.Status}");

                replyStatus.ObjStatus = pingReply.Status switch
                {
                    IPStatus.Success => Status.Success,
                    IPStatus.TimedOut => Status.TimedOut,
                };
              
            }
            catch (Exception ex)
            {
                replyStatus.Change(null, $"{replyStatus.Message}{ex.Message}");
            }
            return replyStatus;
        }
    }
}
