using System.Runtime.InteropServices;
using Avalonia.Platform;
using Mahjong.App.Controls;
using Mahjong.Core;

namespace Mahjong.App.Services
{
    public enum SoundCue
    {
        Click,
        Shuffle,
        Draw,
        Discard,
        Peng,
        Kong,
        Hu,
        SelfDraw,
        DrawRound
    }

    public enum VoiceStyle
    {
        SweetFemale = 0,
        LivelyFemale = 1,
        BrightMale = 2,
        SteadyMale = 3
    }

    public interface IAudioOutput : IDisposable
    {
        bool TryPlay(byte[] wave);

        void Stop();
    }

    public sealed class GameAudio : IDisposable
    {
        private readonly IAudioOutput output;
        private readonly Dictionary<string, WaveClip> clips = [];
        private bool enabled = true;
        private bool disposed;
        private int volume = 70;
        private long blockedUntil;
        private int currentPriority;
        private VoiceStyle style;

        public bool IsBusy => Enabled && Volume > 0 && currentPriority >= 1
            && Environment.TickCount64 < blockedUntil;

        public bool Enabled
        {
            get => enabled;
            set
            {
                enabled = value;

                if (!value)
                {
                    output.Stop();
                    blockedUntil = 0;
                }
            }
        }

        public int Volume
        {
            get => volume;
            set
            {
                var next = Math.Clamp(value, 0, 100);

                if (next != volume)
                {
                    output.Stop();
                    volume = next;
                    clips.Clear();
                    blockedUntil = 0;
                }
            }
        }

        public VoiceStyle Style
        {
            get => style;
            set
            {
                var next = Enum.IsDefined(value) ? value : VoiceStyle.SweetFemale;

                if (next != style)
                {
                    Stop();
                    style = next;
                }
            }
        }

        public static Func<IAudioOutput> OutputFactory { get; set; } = () => new WindowsWaveOutput();

        public GameAudio(IAudioOutput? audioOutput = null)
        {
            output = audioOutput ?? OutputFactory();
        }

        public static string AssetName(SoundCue cue, VoiceStyle style = VoiceStyle.SweetFemale)
        {
            var name = cue switch
            {
                SoundCue.Click => "click",
                SoundCue.Shuffle => "shuffle",
                SoundCue.Draw => "draw",
                SoundCue.Discard => "discard",
                SoundCue.Peng => "peng",
                SoundCue.Kong => "kong",
                SoundCue.Hu => "hu",
                SoundCue.SelfDraw => "selfdraw",
                SoundCue.DrawRound => "drawround",
                _ => throw new ArgumentOutOfRangeException(nameof(cue))
            };

            return cue is SoundCue.Peng or SoundCue.Kong or SoundCue.Hu
                or SoundCue.SelfDraw or SoundCue.DrawRound ? VoiceAssetName(name, style) : name;
        }

        public static string DiscardAssetName(Tile tile, VoiceStyle style = VoiceStyle.SweetFemale)
        {
            return VoiceAssetName("tile-" + TilePainter.TileAssetName(tile)[..^4], style);
        }

        private static string VoiceAssetName(string name, VoiceStyle style)
        {
            return style switch
            {
                VoiceStyle.LivelyFemale => "voices/lively/" + name,
                VoiceStyle.BrightMale => "voices/bright/" + name,
                VoiceStyle.SteadyMale => "voices/steady/" + name,
                _ => name
            };
        }

        public bool PlayDiscard(Tile tile, bool force = true)
        {
            return PlayCore(SoundCue.Discard, force, DiscardAssetName(tile, Style));
        }

        public bool Play(SoundCue cue, bool force = false)
        {
            return PlayCore(cue, force, null);
        }

        private bool PlayCore(SoundCue cue, bool force, string? resourceName)
        {
            if (disposed || !Enabled || Volume == 0)
            {
                return false;
            }

            var priority = cue switch
            {
                SoundCue.Hu or SoundCue.SelfDraw or SoundCue.DrawRound => 3,
                SoundCue.Peng or SoundCue.Kong or SoundCue.Shuffle => 2,
                SoundCue.Discard => 1,
                _ => 0
            };

            // 重要动作语音不会被紧随其后的摸牌声或按钮声截断。
            if (!force && Environment.TickCount64 < blockedUntil && priority < currentPriority)
            {
                return false;
            }

            var name = resourceName ?? AssetName(cue, Style);

            try
            {
                if (!clips.TryGetValue(name, out var clip))
                {
                    var uri = new Uri("avares://Mahjong.App/Assets/Audio/" + name + ".wav");
                    using var stream = AssetLoader.Open(uri);
                    using var memory = new MemoryStream();
                    stream.CopyTo(memory);
                    clip = WaveClip.Parse(memory.ToArray(), Volume);
                    clips.Add(name, clip);
                }

                if (!output.TryPlay(clip.Data))
                {
                    return false;
                }

                currentPriority = priority;
                blockedUntil = Environment.TickCount64 + (long)clip.Duration.TotalMilliseconds;
                return true;
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException
                or DllNotFoundException or EntryPointNotFoundException)
            {
                return false;
            }
        }

        public void Stop()
        {
            output.Stop();
            blockedUntil = 0;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            output.Dispose();
            clips.Clear();
        }

        private sealed class WindowsWaveOutput : IAudioOutput
        {
            private GCHandle pinnedWave;

            public bool TryPlay(byte[] wave)
            {
                if (!OperatingSystem.IsWindows())
                {
                    return false;
                }

                Stop();
                pinnedWave = GCHandle.Alloc(wave, GCHandleType.Pinned);
                var started = PlaySoundW(pinnedWave.AddrOfPinnedObject(), 0, 0x0001 | 0x0002 | 0x0004);

                if (!started)
                {
                    Stop();
                }

                return started;
            }

            public void Stop()
            {
                if (!pinnedWave.IsAllocated)
                {
                    return;
                }

                // 异步播放期间固定 WAV 缓冲区，停止播放后再释放。
                PlaySoundW(0, 0, 0);
                pinnedWave.Free();
            }

            public void Dispose()
            {
                Stop();
            }

            [DllImport("winmm.dll", ExactSpelling = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool PlaySoundW(nint sound, nint module, uint flags);
        }
    }
}
