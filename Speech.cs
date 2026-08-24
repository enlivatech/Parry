using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechSynthesis;

namespace Parry;

internal static class Speech
{
    private const int MaxChars = 4000;
    private static readonly object Gate = new();
    private static SpeechSynthesizer? _synth;
    private static MediaPlayer? _player;
    private static SpeechSynthesisStream? _stream;
    private static MediaSource? _source;
    private static int _token;

    public static void Speak(string text)
    {
        var clip = (text ?? "").Trim();
        if (clip.Length == 0)
            return;
        if (clip.Length > MaxChars)
            clip = clip[..MaxChars];

        if (SpeechSynthesizer.AllVoices.Count == 0)
            throw new InvalidOperationException("本机没有可用的语音。");

        var token = Interlocked.Increment(ref _token);
        _ = SpeakAsync(clip, token);
    }

    public static void Dispose()
    {
        Interlocked.Increment(ref _token);
        lock (Gate)
        {
            try { _player?.Pause(); } catch { }
            _player?.Dispose();
            _player = null;
            _source?.Dispose();
            _source = null;
            _stream?.Dispose();
            _stream = null;
            _synth?.Dispose();
            _synth = null;
        }
    }

    private static async Task SpeakAsync(string clip, int token)
    {
        SpeechSynthesizer synth;
        lock (Gate)
        {
            StopLocked();
            synth = _synth ??= new SpeechSynthesizer();
        }

        var voice = PickVoice();
        if (voice is not null)
            synth.Voice = voice;

        var stream = await synth.SynthesizeTextToStreamAsync(clip);
        if (token != _token)
        {
            stream.Dispose();
            return;
        }

        lock (Gate)
        {
            if (token != _token)
            {
                stream.Dispose();
                return;
            }

            _stream?.Dispose();
            _source?.Dispose();
            _stream = stream;
            _source = MediaSource.CreateFromStream(stream, stream.ContentType);
            _player ??= new MediaPlayer();
            _player.Source = _source;
            _player.Play();
        }
    }

    private static void StopLocked()
    {
        try { _player?.Pause(); } catch { }
        if (_player is not null)
            _player.Source = null;
        _source?.Dispose();
        _source = null;
        _stream?.Dispose();
        _stream = null;
    }

    private static VoiceInformation? PickVoice()
    {
        var voices = SpeechSynthesizer.AllVoices;
        return voices.FirstOrDefault(v => Contains(v.DisplayName, "Yaoyao") || Contains(v.DisplayName, "瑶瑶"))
            ?? SpeechSynthesizer.DefaultVoice;
    }

    private static bool Contains(string value, string part) =>
        value.Contains(part, StringComparison.OrdinalIgnoreCase);
}
