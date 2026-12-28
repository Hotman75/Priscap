using System.Net;
using System.Net.Sockets;
using Lextm.SharpSnmpLib;
using Lextm.SharpSnmpLib.Messaging;
using Lextm.SharpSnmpLib.Security;
using PrinterApp.Snmp;

namespace PrinterApp.Snmp.Tests;

/// <summary>A device that answers over SNMP, on a free port of this computer.</summary>
internal sealed class SnmpResponder : IDisposable
{
    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly CancellationTokenSource _stop = new();
    private readonly SortedList<ObjectIdentifier, ISnmpData> _values = [];
    private int _questions;

    public SnmpResponder()
    {
        _socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        _ = RunAsync();
    }

    public SnmpOptions Options => new() { Port = ((IPEndPoint)_socket.LocalEndPoint!).Port, AnswerTimeout = TimeSpan.FromMilliseconds(300) };

    public int Questions => _questions;

    /// <summary>The other version gets no answer, as on a real device where it is off.</summary>
    public VersionCode? OnlyVersion { get; init; }

    /// <summary>The first questions are lost.</summary>
    public int Lost { get; init; }

    /// <summary>Stops answering after so many questions.</summary>
    public int SilentAfter { get; init; } = int.MaxValue;

    /// <summary>Says nothing to a question about several values.</summary>
    public bool TakesOneAtATime { get; init; }

    /// <summary>Sends this before each answer.</summary>
    public byte[]? Noise { get; init; }

    /// <summary>Always gives the first value, without ever moving forward.</summary>
    public bool TurnsInCircles { get; init; }

    public SnmpResponder With(string id, int value) => Add(id, new Integer32(value));

    public SnmpResponder With(string id, string value) => Add(id, new OctetString(value));

    public SnmpResponder With(string id, params byte[] value) => Add(id, new OctetString(value));

    public void Dispose()
    {
        _stop.Cancel();
        _socket.Dispose();
        _stop.Dispose();
    }

    private SnmpResponder Add(string id, ISnmpData value)
    {
        lock (_values) _values[new ObjectIdentifier(id)] = value;
        return this;
    }

    private async Task RunAsync()
    {
        var buffer = new byte[4096];
        try
        {
            while (true)
            {
                var got = await _socket.ReceiveFromAsync(buffer, new IPEndPoint(IPAddress.Any, 0), _stop.Token);
                if (++_questions <= Lost || _questions > SilentAfter) continue;
                var question = MessageFactory.ParseMessages(buffer, 0, got.ReceivedBytes, new UserRegistry())[0];
                if (OnlyVersion is { } only && question.Version != only) continue;
                if (TakesOneAtATime && question.Pdu().Variables.Count > 1) continue;
                if (Noise is not null) await _socket.SendToAsync(Noise, got.RemoteEndPoint, _stop.Token);
                await _socket.SendToAsync(Answer(question).ToBytes(), got.RemoteEndPoint, _stop.Token);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
        {
            // The test is over.
        }
    }

    private ResponseMessage Answer(ISnmpMessage question)
    {
        var isFirst = question.Version == VersionCode.V1;
        var asked = question.Pdu().Variables;
        var found = asked.Select(v => Next(v.Id)).ToList();
        var missing = found.IndexOf(null);
        // The first version refuses the whole question for one value that does not exist.
        if (isFirst && missing >= 0) return Message(ErrorCode.NoSuchName, missing + 1, [.. asked.Select(v => new Variable(v.Id, new Null()))]);
        return Message(ErrorCode.NoError, 0, [.. found.Select((v, i) => v ?? new Variable(asked[i].Id, new EndOfMibView()))]);

        ResponseMessage Message(ErrorCode error, int place, List<Variable> variables) =>
            new(question.RequestId(), question.Version, question.Parameters.UserName, error, place, variables);
    }

    private Variable? Next(ObjectIdentifier asked)
    {
        lock (_values)
        {
            var place = TurnsInCircles ? 0 : _values.Keys.TakeWhile(k => k.CompareTo(asked) <= 0).Count();
            return place < _values.Count ? new Variable(_values.Keys[place], _values.Values[place]) : null;
        }
    }
}
