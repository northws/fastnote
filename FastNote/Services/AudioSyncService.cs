using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Windows.Threading;

namespace FastNote.Services;

public sealed class AudioSyncService : IDisposable
{
    private readonly MediaPlayer _player = new();
    private readonly DispatcherTimer _positionTimer;
    private DateTimeOffset? _recordingStart;
    private string? _recordingFilePath;

    public AudioSyncService()
    {
        _positionTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(120)
        };

        _positionTimer.Tick += (_, _) => PositionUpdated?.Invoke(this, _player.Position);
        _player.MediaOpened += (_, _) =>
        {
            DurationChanged?.Invoke(this, _player.NaturalDuration.HasTimeSpan ? _player.NaturalDuration.TimeSpan : TimeSpan.Zero);
        };
        _player.MediaEnded += (_, _) => PlaybackStateChanged?.Invoke(this, false);
    }

    public event EventHandler<TimeSpan>? PositionUpdated;

    public event EventHandler<TimeSpan>? DurationChanged;

    public event EventHandler<bool>? RecordingStateChanged;

    public event EventHandler<bool>? PlaybackStateChanged;

    public bool IsRecording { get; private set; }

    public bool IsPlaying { get; private set; }

    public double SpeedRatio
    {
        get => _player.SpeedRatio;
        set => _player.SpeedRatio = Math.Clamp(value, 0.5, 3.0);
    }

    public TimeSpan CurrentRecordingElapsed => _recordingStart is null
        ? TimeSpan.Zero
        : DateTimeOffset.Now - _recordingStart.Value;

    public void StartRecording(string targetFolder, string noteId)
    {
        Directory.CreateDirectory(targetFolder);
        var fileName = $"{noteId}-{DateTime.Now:yyyyMMdd-HHmmss}.wav";
        _recordingFilePath = Path.Combine(targetFolder, fileName);

        EnsureMciSuccess("open new type waveaudio alias fastnote_recorder");
        EnsureMciSuccess("set fastnote_recorder time format ms");
        EnsureMciSuccess("record fastnote_recorder");

        IsRecording = true;
        _recordingStart = DateTimeOffset.Now;
        RecordingStateChanged?.Invoke(this, true);
    }

    public string? StopRecording()
    {
        if (!IsRecording || string.IsNullOrWhiteSpace(_recordingFilePath))
        {
            return null;
        }

        EnsureMciSuccess($"save fastnote_recorder \"{_recordingFilePath}\"");
        EnsureMciSuccess("close fastnote_recorder");

        IsRecording = false;
        _recordingStart = null;
        RecordingStateChanged?.Invoke(this, false);

        LoadAudio(_recordingFilePath);
        return _recordingFilePath;
    }

    public void LoadAudio(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Audio file not found.", filePath);
        }

        _player.Open(new Uri(filePath, UriKind.Absolute));
    }

    public void Play()
    {
        _player.Play();
        IsPlaying = true;
        _positionTimer.Start();
        PlaybackStateChanged?.Invoke(this, true);
    }

    public void Pause()
    {
        _player.Pause();
        IsPlaying = false;
        _positionTimer.Stop();
        PlaybackStateChanged?.Invoke(this, false);
    }

    public void Seek(TimeSpan target)
    {
        if (target < TimeSpan.Zero)
        {
            target = TimeSpan.Zero;
        }

        _player.Position = target;
    }

    public void Skip(TimeSpan delta)
    {
        Seek(_player.Position + delta);
    }

    public void Dispose()
    {
        if (IsRecording)
        {
            _ = StopRecording();
        }

        _positionTimer.Stop();
        _player.Close();
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, StringBuilder? returnValue, int returnLength, IntPtr callbackHandle);

    private static void EnsureMciSuccess(string command)
    {
        var result = mciSendString(command, null, 0, IntPtr.Zero);
        if (result == 0)
        {
            return;
        }

        var errorText = new StringBuilder(256);
        _ = mciGetErrorString(result, errorText, errorText.Capacity);
        throw new InvalidOperationException($"MCI command failed: {command}. {errorText}");
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern bool mciGetErrorString(int errorCode, StringBuilder errorText, int errorTextSize);
}
