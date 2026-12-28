using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace PrinterApp.Documents.Tests.Making;

/// <summary>The standard protection with a 128-bit RC4 key (PDF 1.7, 7.6.3): weak, but simple and still met.</summary>
internal sealed class PdfEncryption
{
    private const int Permissions = -4;

    private static readonly byte[] Padding = Convert.FromHexString("28BF4E5E4E758A4164004E56FFFA01082E2E00B6D0683E802F0CA9FE6453697A");
    private readonly byte[] _key;
    private readonly byte[] _owner;
    private readonly byte[] _user;

    public PdfEncryption(string password)
    {
        var id = Convert.FromHexString(Id);
        var padded = Encoding.Latin1.GetBytes(password).Concat(Padding).Take(32).ToArray();
        _owner = Rounds(Repeat(Md5(padded)), padded);
        var permissions = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(permissions, Permissions);
        _key = Repeat(Md5([.. padded, .. _owner, .. permissions, .. id]));
        _user = [.. Rounds(_key, Md5([.. Padding, .. id])), .. new byte[16]];
    }

    public string Id { get; } = "00112233445566778899AABBCCDDEEFF";

    public string Dictionary =>
        $"<< /Filter /Standard /V 2 /R 3 /Length 128 /P {Permissions} /O <{Convert.ToHexString(_owner)}> /U <{Convert.ToHexString(_user)}> >>";

    public byte[] Apply(int number, byte[] data) =>
        Rc4(Md5([.. _key, (byte)number, (byte)(number >> 8), (byte)(number >> 16), 0, 0]), data);

    private static byte[] Repeat(byte[] hash)
    {
        for (var i = 0; i < 50; i++) hash = Md5(hash);
        return hash;
    }

    private static byte[] Rounds(byte[] key, byte[] data)
    {
        for (var i = 0; i < 20; i++) data = Rc4([.. key.Select(b => (byte)(b ^ i))], data);
        return data;
    }

#pragma warning disable CA5351 // Required by the format.
    private static byte[] Md5(byte[] data) => MD5.HashData(data);
#pragma warning restore CA5351

    private static byte[] Rc4(byte[] key, byte[] data)
    {
        var state = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
        for (int i = 0, j = 0; i < 256; i++)
        {
            j = (j + state[i] + key[i % key.Length]) & 255;
            (state[i], state[j]) = (state[j], state[i]);
        }
        var result = new byte[data.Length];
        for (int n = 0, i = 0, j = 0; n < data.Length; n++)
        {
            i = (i + 1) & 255;
            j = (j + state[i]) & 255;
            (state[i], state[j]) = (state[j], state[i]);
            result[n] = (byte)(data[n] ^ state[(state[i] + state[j]) & 255]);
        }
        return result;
    }
}
