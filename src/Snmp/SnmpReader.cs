using System.Net;
using System.Net.Sockets;
using Lextm.SharpSnmpLib;
using Lextm.SharpSnmpLib.Messaging;
using Lextm.SharpSnmpLib.Security;

namespace PrinterApp.Snmp;

/// <summary>
/// Reads the tables of one device. It only knows how to ask for the next value: nothing here can
/// change a setting. Not for several uses at the same time.
/// </summary>
public sealed class SnmpReader : IDisposable
{
    private static readonly UserRegistry NoUsers = new();

    private readonly SnmpOptions _options;
    private readonly OctetString _community;
    private readonly Socket _socket;
    private readonly IPEndPoint _device;
    private readonly byte[] _buffer = new byte[ushort.MaxValue];
    private readonly CancellationTokenSource _total;
    private VersionCode? _version;
    private int _lastRequestId = Random.Shared.Next(1, 1 << 24);

    public SnmpReader(IPAddress device, SnmpOptions? options = null)
    {
        _options = options ?? new();
        _community = new OctetString(_options.Community);
        _device = new IPEndPoint(device, _options.Port);
        _socket = new Socket(device.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
        _total = new CancellationTokenSource(_options.TotalTimeout);
    }

    /// <summary>True once the device gave one answer.</summary>
    public bool HasAnswered => _version is not null;

    /// <summary>Reads one column of a table.</summary>
    /// <returns>The values by row: what follows the column in their identifiers. Empty when the device does not have it.</returns>
    /// <exception cref="SnmpException">There was no usable answer.</exception>
    public async Task<IReadOnlyList<KeyValuePair<string, SnmpValue>>> ReadColumnAsync(string column, CancellationToken cancellationToken) =>
        (await ReadColumnsAsync([column], cancellationToken))[0];

    /// <summary>Reads several columns of a table, all in the same questions: much shorter than one after the other.</summary>
    /// <returns>One list per column, as <see cref="ReadColumnAsync"/> gives it.</returns>
    /// <exception cref="SnmpException">There was no usable answer.</exception>
    public async Task<IReadOnlyList<IReadOnlyList<KeyValuePair<string, SnmpValue>>>> ReadColumnsAsync(IReadOnlyList<string> columns, CancellationToken cancellationToken)
    {
        var all = columns.Select(c => new ColumnCursor(c, _options.MaximumRows)).ToList();
        var isOneByOne = false;
        while (all.Where(c => !c.IsAtEnd).ToList() is { Count: > 0 } open)
        {
            if (isOneByOne) open = open[..1];
            var answer = await AskNextAsync([.. open.Select(c => c.Current)], canBeSilent: open.Count > 1, cancellationToken);
            if (answer is null && open.Count > 1)
            {
                // Version 1 refuses the whole question for one missing value, and some devices only take one at a time.
                isOneByOne = true;
                continue;
            }
            foreach (var (i, cursor) in open.Index()) cursor.Accept(answer?[i]);
        }
        return [.. all.Select(c => c.Rows)];
    }

    public void Dispose()
    {
        _socket.Dispose();
        _total.Dispose();
    }

    /// <param name="canBeSilent">Gives null instead of failing when nothing comes: a simpler question may get an answer.</param>
    /// <returns>One value per identifier, or null when the device refuses the question or is at the end of what it knows.</returns>
    private async Task<IReadOnlyList<Variable>?> AskNextAsync(IReadOnlyList<ObjectIdentifier> ids, bool canBeSilent, CancellationToken cancellationToken)
    {
        // Version 1 first: every printer that answers has it. The one that answered is then kept.
        VersionCode[] attempts = _version is { } known ? [known, known, known] : [VersionCode.V1, VersionCode.V2, VersionCode.V1];
        foreach (var version in attempts)
        {
            if (await TryAskAsync(version, ids, cancellationToken) is not { } answer) continue;
            _version = version;
            return answer.ErrorStatus.ToInt32() == 0 && answer.Variables.Count == ids.Count ? [.. answer.Variables] : null;
        }
        return canBeSilent ? null : throw new SnmpException("The device does not answer over SNMP.");
    }

    /// <returns>Null when nothing usable came in time.</returns>
    private async Task<ISnmpPdu?> TryAskAsync(VersionCode version, IReadOnlyList<ObjectIdentifier> ids, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _total.Token);
        limit.CancelAfter(_options.AnswerTimeout);
        var requestId = ++_lastRequestId;
        try
        {
            // Once connected, only the answers of this device come in.
            if (!_socket.Connected) await _socket.ConnectAsync(_device, limit.Token);
            var question = new GetNextRequestMessage(requestId, version, _community, [.. ids.Select(id => new Variable(id))]);
            await _socket.SendAsync(question.ToBytes(), limit.Token);
            while (true)
            {
                var length = await _socket.ReceiveAsync(_buffer, limit.Token);
                if (Parse(_buffer.AsSpan(0, length).ToArray(), requestId) is { } answer) return answer;
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return _total.IsCancellationRequested ? throw new SnmpException("The device is too slow over SNMP.") : null;
        }
        catch (SocketException ex)
        {
            throw new SnmpException("The device cannot be asked over SNMP.", ex);
        }
    }

    /// <returns>Null for a late answer to another question, or for bytes that are not an answer.</returns>
    private static ISnmpPdu? Parse(byte[] bytes, int requestId)
    {
        try
        {
            return MessageFactory.ParseMessages(bytes, NoUsers) is [ResponseMessage answer] && answer.RequestId() == requestId ? answer.Pdu() : null;
        }
#pragma warning disable CA1031 // The library throws many types on bytes from the network: all mean the same here.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }
}
