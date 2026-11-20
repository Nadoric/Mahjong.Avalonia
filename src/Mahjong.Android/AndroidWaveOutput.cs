using Android.App;
using Android.Content;
using Android.Media;
using Android.Util;
using Mahjong.App.Services;

namespace Mahjong.Android
{
    public sealed class AndroidWaveOutput : IAudioOutput
    {
        private const string Tag = "MahjongAudio";
        private AudioTrack? track;

        public bool TryPlay(byte[] wave)
        {
            Stop();

            try
            {
                var clip = WaveClip.Parse(wave, 100);
                var channel = clip.Channels == 1 ? ChannelOut.Mono : ChannelOut.Stereo;
                var minBuffer = AudioTrack.GetMinBufferSize(
                    clip.SampleRate, channel, global::Android.Media.Encoding.Pcm16bit);

                if (minBuffer <= 0)
                {
                    Log.Warn(Tag, $"GetMinBufferSize={minBuffer} rate={clip.SampleRate} ch={clip.Channels}");
                    return false;
                }

                using var attributes = new AudioAttributes.Builder()
                    .SetUsage(AudioUsageKind.Game)!
                    .SetContentType(AudioContentType.Sonification)!
                    .Build()!;
                using var format = new AudioFormat.Builder()
                    .SetEncoding(global::Android.Media.Encoding.Pcm16bit)!
                    .SetSampleRate(clip.SampleRate)!
                    .SetChannelMask(channel)!
                    .Build()!;

                // 短音效可能小于 GetMinBufferSize，Static 模式会初始化失败并被静默吞掉。
                var bufferSize = Math.Max(minBuffer, 4096);
                track = new AudioTrack.Builder()
                    .SetAudioAttributes(attributes)!
                    .SetAudioFormat(format)!
                    .SetTransferMode(AudioTrackMode.Stream)!
                    .SetBufferSizeInBytes(bufferSize)!
                    .Build()!;

                if (track.State != AudioTrackState.Initialized)
                {
                    Log.Warn(Tag, $"AudioTrack not initialized: state={track.State} minBuf={minBuffer}");
                    Stop();
                    return false;
                }

                track.SetVolume(1f);
                RequestFocus(attributes);
                track.Play();

                var offset = clip.DataOffset;
                var remaining = clip.DataLength;
                var totalWritten = 0;

                while (remaining > 0)
                {
                    var written = track.Write(clip.Data, offset, remaining);
                    if (written < 0)
                    {
                        Log.Warn(Tag, $"Write error {written} after {totalWritten}/{clip.DataLength}");
                        Stop();
                        return false;
                    }

                    if (written == 0)
                    {
                        break;
                    }

                    offset += written;
                    remaining -= written;
                    totalWritten += written;
                }

                Log.Info(Tag,
                    $"play session={track.AudioSessionId} state={track.State} play={track.PlayState} " +
                    $"written={totalWritten}/{clip.DataLength} rate={clip.SampleRate} ch={clip.Channels} minBuf={minBuffer}");
                return totalWritten > 0;
            }
            catch (Exception exception)
            {
                Log.Error(Tag, "TryPlay failed: " + exception);
                Stop();
                return false;
            }
        }

        public void Stop()
        {
            if (track is null)
            {
                return;
            }

            try
            {
                if (track.PlayState == PlayState.Playing)
                {
                    track.Stop();
                }

                track.Release();
            }
            catch (Exception exception)
            {
                Log.Warn(Tag, "Stop: " + exception.Message);
            }
            finally
            {
                track.Dispose();
                track = null;
            }
        }

        public void Dispose()
        {
            Stop();
        }

        private static void RequestFocus(AudioAttributes attributes)
        {
            try
            {
                if (Application.Context?.GetSystemService(Context.AudioService) is not AudioManager manager)
                {
                    return;
                }

                if (OperatingSystem.IsAndroidVersionAtLeast(26))
                {
                    using var request = new AudioFocusRequestClass.Builder(AudioFocus.GainTransientMayDuck)
                        .SetAudioAttributes(attributes)
                        .Build()!;
                    manager.RequestAudioFocus(request);
                }
                else
                {
#pragma warning disable CS0618
                    manager.RequestAudioFocus(null, global::Android.Media.Stream.Music, AudioFocus.GainTransientMayDuck);
#pragma warning restore CS0618
                }
            }
            catch (Exception exception)
            {
                Log.Warn(Tag, "audio focus: " + exception.Message);
            }
        }
    }
}