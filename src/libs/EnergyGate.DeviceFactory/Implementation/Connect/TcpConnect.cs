using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.DeviceFactory.Abstractions.Base;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Exceptions;
using System.Net.Sockets;

namespace EnergyGate.DeviceFactory.Implementation.Connect;

/// <summary>Реализует обмен с прибором через TCP-соединение.</summary>
public class TcpConnect : VirtualPortConnect
{
    private TcpClient? tcpClient;
    private NetworkStream? networkStream;

    public TcpConnect(ConnectOptions? options, IConnectHelper connectHelper) : base(options, connectHelper)
    {     
    }

    public override async Task Connect()
    {      
        tcpClient = new TcpClient();
        var tryConnect = 0;
        while (tryConnect < _connectOptions?.ConnectAttempts)
        {
           if (tcpClient.Connected) break;
            try
            {
                await tcpClient.ConnectAsync(_connectOptions.Tcp.Host, int.Parse(_connectOptions.Tcp.Port));
                networkStream = tcpClient.GetStream();
                networkStream.ReadTimeout = _connectOptions?.ReadTimeout ?? 5000;
                tryConnect = 0;
            }
            catch (Exception e)
            {
                UnitStatus.Change(null, $"Connect() ошибка #{tryConnect} {e.Message}");
                tryConnect++;
                await Task.Delay(_connectOptions.SleepConnect);
                Disconnect();
                continue;
            }
        }
        if (tryConnect >= _connectOptions?.ConnectAttempts)
        {
            Disconnect();
            throw new ReadException(UnitStatus.Message);
        }
    }

    public override void Disconnect()
    {
        if (networkStream is not null)
            networkStream?.Close();
        tcpClient?.Close();
    }

    public override async Task<Status> CheckStatus()
    {
        if (_connectOptions?.Tcp.Host is null || int.Parse(_connectOptions.Tcp.Port) <= 0)
        {
            UnitStatus.Change(Status.NotFound, "TCP host or port is not configured");
            return UnitStatus.ObjStatus;   

        }

        try
        {
            // Check existing main connection
            if (tcpClient?.Connected == true)
            {
                UnitStatus.Change(Status.Found, $"TCP connection found at {_connectOptions.Tcp.Host}:{_connectOptions.Tcp.Port}");
                return UnitStatus.ObjStatus;
            }

            // Perform a test connection with a timeout
            using (var testClient = new TcpClient())
            {
                // Set timeouts (optional, but ConnectAsync uses cancellation)
                testClient.ReceiveTimeout = 5000;
                testClient.SendTimeout = 5000;

                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                {
                    try
                    {
                        await testClient.ConnectAsync(_connectOptions.Tcp.Host, int.Parse(_connectOptions.Tcp.CheckPort), cts.Token);
                        // Connection succeeded
                        UnitStatus.Change(Status.Found, $"TCP host {_connectOptions.Tcp.Host}:{_connectOptions.Tcp.Port} is available");
                    }
                    catch (OperationCanceledException)
                    {
                        UnitStatus.Change(Status.NotFound, $"TCP host {_connectOptions.Tcp.Host}:{_connectOptions.Tcp.Port} is not accessible (timeout)");
                    }
                    // Other exceptions (SocketException, ArgumentException) will be caught below
                }
            }
        }
        catch (SocketException sex) when (sex.SocketErrorCode == SocketError.HostNotFound)
        {
            UnitStatus.Change(Status.NotFound, $"TCP host {_connectOptions?.Tcp.Host} not found - {sex.Message}");
        }
        catch (SocketException sex)
        {
            UnitStatus.Change(Status.NotFound, $"TCP socket error for {_connectOptions?.Tcp.Host}:{_connectOptions?.Tcp.Port} - {sex.SocketErrorCode}: {sex.Message}");
        }
        catch (ArgumentException aex)
        {
            UnitStatus.Change(Status.NotFound, $"TCP invalid host or port: {aex.Message}");
        }
        catch (Exception ex)
        {
            UnitStatus.Change(Status.NotFound, $"TCP check failed: {ex.Message}");
        }
        return UnitStatus.ObjStatus;
    }

    protected override async Task PerformReadWrite(byte[]? writeBuffer, int bytesToRead, CancellationToken? token)
    {
        if (networkStream is not null)
        { // Создаём токены отмены для чтения и записи с таймаутами и связываем их с внешним token (если передан)
            using var writeTimeoutCts = new CancellationTokenSource(_connectOptions?.WriteTimeout ?? 5000);
                     
          //  using var linkedWrite = CancellationTokenSource.CreateLinkedTokenSource(token.Value ?? CancellationToken.None, writeTimeoutCts.Token);
           
            await networkStream.WriteAsync(writeBuffer, 0, writeBuffer?.Length ?? 0, writeTimeoutCts.Token);
            
            await Task.Delay(_connectOptions?.SleepRead ?? 200);
            //PipeReader reader = PipeReader.Create(networkStream);
            //try
            //{
            //    using var timeoutCts = new CancellationTokenSource(networkStream.ReadTimeout);
            //    // 2. Pass the token directly into the ReadAsync call
            //    ReadResult result = await reader.ReadAsync(timeoutCts.Token);
                
            //}
            //catch (OperationCanceledException)
            //{
            //    // 3. Handle the read timeout event gracefully here
            //    Console.WriteLine("The read operation timed out.");
                
            //}
            while (true)
            {
                int result;

                using var timeoutCts = new CancellationTokenSource(_connectOptions?.ReadTimeout ?? 5000);

                using (timeoutCts.Token.Register(networkStream.Close))
                using (token?.Register(timeoutCts.Cancel))
                {
                    try
                    {
                        result = await networkStream.ReadAsync(readBuffer, 0, bytesToRead, token.Value);
                    }
                    catch (OperationCanceledException) when (token?.IsCancellationRequested == true)
                    {
                        throw;
                    }
                    catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
                    {
                        throw new TimeoutException("The asynchronous read operation timed out.");
                    }
                    catch (IOException) when (timeoutCts.IsCancellationRequested && !token?.IsCancellationRequested == true)
                    {
                        throw new TimeoutException("The asynchronous read operation timed out.");
                    }
                }
                if (result == bytesToRead) break;
            }
        }
    }
    public override string ToString() => $"{Options?.Family} [{Options?.Tcp.Port}]";
}
