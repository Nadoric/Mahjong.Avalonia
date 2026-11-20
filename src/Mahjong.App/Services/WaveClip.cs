using System.Buffers.Binary;
using System.Text;

namespace Mahjong.App.Services
{
    public sealed record WaveClip(
        byte[] Data,
        TimeSpan Duration,
        int DataOffset,
        int DataLength,
        int SampleRate,
        int Channels)
    {
        public static WaveClip Parse(byte[] source, int volume)
        {
            if (source.Length < 44 || Encoding.ASCII.GetString(source, 0, 4) != "RIFF"
                || Encoding.ASCII.GetString(source, 8, 4) != "WAVE")
            {
                throw new InvalidDataException("不是有效的 WAV 音效。");
            }

            var pcm = false;
            var byteRate = 0;
            var sampleRate = 0;
            var channelCount = 0;
            var dataOffset = -1;
            var dataLength = 0;

            for (var offset = 12; offset + 8 <= source.Length;)
            {
                var size = BinaryPrimitives.ReadUInt32LittleEndian(source.AsSpan(offset + 4, 4));

                if (size > source.Length - offset - 8)
                {
                    throw new InvalidDataException("WAV 数据块不完整。");
                }

                var length = (int)size;
                var type = Encoding.ASCII.GetString(source, offset, 4);
                var begin = offset + 8;

                if (type == "fmt " && length >= 16)
                {
                    var format = BinaryPrimitives.ReadUInt16LittleEndian(source.AsSpan(begin, 2));
                    var channels = BinaryPrimitives.ReadUInt16LittleEndian(source.AsSpan(begin + 2, 2));
                    var bits = BinaryPrimitives.ReadUInt16LittleEndian(source.AsSpan(begin + 14, 2));
                    byteRate = BinaryPrimitives.ReadInt32LittleEndian(source.AsSpan(begin + 8, 4));
                    sampleRate = BinaryPrimitives.ReadInt32LittleEndian(source.AsSpan(begin + 4, 4));
                    channelCount = channels;
                    pcm = format == 1 && channels is 1 or 2 && bits == 16;
                }
                else if (type == "data")
                {
                    dataOffset = begin;
                    dataLength = length;
                }

                offset = begin + length + (length & 1);
            }

            if (!pcm || byteRate <= 0 || dataOffset < 0 || dataLength < 2 || dataLength % 2 != 0)
            {
                throw new InvalidDataException("音效必须是 16 位 PCM WAV。");
            }

            var data = (byte[])source.Clone();
            var gain = Math.Clamp(volume, 0, 100);

            // 按样本调节本应用的音量，不修改系统或其他应用的音量。
            for (var offset = dataOffset; offset < dataOffset + dataLength; offset += 2)
            {
                var sample = BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(offset, 2));
                BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(offset, 2), (short)(sample * gain / 100));
            }

            return new WaveClip(data, TimeSpan.FromSeconds((double)dataLength / byteRate),
                dataOffset, dataLength, sampleRate, channelCount);
        }
    }
}
