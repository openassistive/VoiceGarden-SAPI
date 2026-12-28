using System.Runtime.InteropServices;
using System.Text;

namespace VoiceGarden.UI.Services;

/// <summary>Record a short PCM reference with Windows' default waveform input device.</summary>
internal sealed class ReferenceMicrophone : IDisposable
{
    private readonly string alias = $"vg{Guid.NewGuid():N}";

    public ReferenceMicrophone()
    {
        Send($"open new type waveaudio alias {alias}");
        try
        {
            Send($"set {alias} format tag pcm channels 1 samplespersec 24000 bitspersample 16 alignment 2 bytespersec 48000");
            Send($"record {alias}");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Save(string path)
    {
        Send($"stop {alias} wait");
        Send($"save {alias} \"{path}\" wait");
    }

    public void Dispose() => mciSendStringW($"close {alias} wait", null, 0, IntPtr.Zero);

    private static void Send(string command)
    {
        uint result = mciSendStringW(command, null, 0, IntPtr.Zero);
        if (result == 0) return;
        var message = new StringBuilder(256);
        mciGetErrorStringW(result, message, message.Capacity);
        throw new IOException($"{message} (MCI {result})");
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint mciSendStringW(string command, StringBuilder? output, int size, IntPtr callback);

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool mciGetErrorStringW(uint error, StringBuilder message, int size);
}
