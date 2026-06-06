namespace PylonUpdater.Core.Protocol.Rs485;

/// <summary>Sequential big-endian reader for decoded INFO payloads (matches the V2.8 layout).</summary>
public sealed class PayloadReader(byte[] data, int offset = 0)
{
    private int _pos = offset;

    public int Position => _pos;
    public int Remaining => data.Length - _pos;

    public byte U8() => data[_pos++];

    public int U16()
    {
        int v = (data[_pos] << 8) | data[_pos + 1];
        _pos += 2;
        return v;
    }

    public short S16() => unchecked((short)U16());

    public int U24()
    {
        int v = (data[_pos] << 16) | (data[_pos + 1] << 8) | data[_pos + 2];
        _pos += 3;
        return v;
    }

    // scaled helpers (per python-pylontech adapters)
    public double Volt() => U16() / 1000.0;       // ToVolt (unsigned)
    public double VoltSigned() => S16() / 1000.0; // cell voltages (signed)
    public double Amp() => S16() / 10.0;           // ToAmp
    public double Celsius() => (S16() - 2731) / 10.0; // Kelvin*10
    public double Kilo() => U16() / 1000.0;        // DivideBy1000 (Ah etc.)
    public double Kilo24() => U24() / 1000.0;
}
