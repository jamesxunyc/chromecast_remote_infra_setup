using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChromecastRemoteIR.Protocol
{
    public enum IrButtonSlot : ushort
    {
        VolumeUp = 0x0018,
        VolumeDown = 0x0019,
        Power = 0x001A,
        Mute = 0x00A4,
        Input = 0x00B2,
        Magic = 0x0139
    }

    public enum IrCodeType : byte
    {
        Disabled = 0,
        OneTime = 1,
        Repeat = 2,
        OneTimePlusRepeat = 3,
        Toggle = 4
    }

    public struct PulsePair
    {
        public ushort MarkCycles;
        public ushort SpaceCycles;

        public PulsePair(ushort markCycles, ushort spaceCycles)
        {
            MarkCycles = markCycles;
            SpaceCycles = spaceCycles;
        }
    }

    public sealed class IrCodePayload
    {
        public const int MaxPayloadBytes = 300;

        public IrCodeType Type { get; set; }
        public byte DutyCyclePercent { get; set; }
        public int CarrierFrequencyHz { get; set; }
        public ushort RepeatDelayCycles { get; set; }
        public List<PulsePair> Sequence1 { get; set; }
        public List<PulsePair> Sequence2 { get; set; }

        public IrCodePayload()
        {
            DutyCyclePercent = 33;
            CarrierFrequencyHz = 38000;
            Sequence1 = new List<PulsePair>();
            Sequence2 = new List<PulsePair>();
        }

        public byte[] ToBytes()
        {
            if (Type == IrCodeType.Disabled)
            {
                return new byte[] { 0x00 };
            }

            if (DutyCyclePercent < 1 || DutyCyclePercent > 99)
            {
                throw new InvalidOperationException("Duty cycle must be between 1 and 99 percent.");
            }

            int freq100 = (int)Math.Round(CarrierFrequencyHz / 100.0);
            if (freq100 < 1 || freq100 > 65535)
            {
                throw new InvalidOperationException("Carrier frequency out of range.");
            }

            List<PulsePair> s1 = Sequence1 ?? new List<PulsePair>();
            List<PulsePair> s2 = Sequence2 ?? new List<PulsePair>();

            int headerLen = (Type == IrCodeType.OneTime) ? 6 : 8;
            int totalPairs = s1.Count;
            if (Type == IrCodeType.OneTimePlusRepeat || Type == IrCodeType.Toggle)
            {
                totalPairs += s2.Count;
            }

            int totalBytes = headerLen + (totalPairs * 4);
            if (totalBytes > MaxPayloadBytes)
            {
                throw new InvalidOperationException(
                    string.Format("Encoded IR payload is {0} bytes, exceeding the {1}-byte remote firmware limit.", totalBytes, MaxPayloadBytes));
            }

            byte[] buf = new byte[totalBytes];
            buf[0] = (byte)Type;
            buf[1] = DutyCyclePercent;
            buf[2] = (byte)((freq100 >> 8) & 0xFF);
            buf[3] = (byte)(freq100 & 0xFF);
            buf[4] = (byte)((s1.Count >> 8) & 0xFF);
            buf[5] = (byte)(s1.Count & 0xFF);

            int offset = 6;
            if (Type == IrCodeType.Repeat)
            {
                buf[6] = (byte)((RepeatDelayCycles >> 8) & 0xFF);
                buf[7] = (byte)(RepeatDelayCycles & 0xFF);
                offset = 8;
            }
            else if (Type == IrCodeType.OneTimePlusRepeat || Type == IrCodeType.Toggle)
            {
                buf[6] = (byte)((s2.Count >> 8) & 0xFF);
                buf[7] = (byte)(s2.Count & 0xFF);
                offset = 8;
            }

            for (int i = 0; i < s1.Count; i++)
            {
                WritePair(buf, offset, s1[i]);
                offset += 4;
            }

            if (Type == IrCodeType.OneTimePlusRepeat || Type == IrCodeType.Toggle)
            {
                for (int i = 0; i < s2.Count; i++)
                {
                    WritePair(buf, offset, s2[i]);
                    offset += 4;
                }
            }

            return buf;
        }

        private static void WritePair(byte[] buf, int offset, PulsePair pair)
        {
            buf[offset] = (byte)((pair.MarkCycles >> 8) & 0xFF);
            buf[offset + 1] = (byte)(pair.MarkCycles & 0xFF);
            buf[offset + 2] = (byte)((pair.SpaceCycles >> 8) & 0xFF);
            buf[offset + 3] = (byte)(pair.SpaceCycles & 0xFF);
        }

        public string ToHex()
        {
            byte[] bytes = ToBytes();
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
            {
                sb.Append(bytes[i].ToString("x2"));
            }
            return sb.ToString();
        }

        public static IrCodePayload Parse(string hex)
        {
            byte[] bytes = HexToBytes(hex);
            return Parse(bytes);
        }

        public static byte[] HexToBytes(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex))
            {
                throw new FormatException("Hex string is empty.");
            }

            StringBuilder cleaned = new StringBuilder(hex.Length);
            for (int i = 0; i < hex.Length; i++)
            {
                char c = hex[i];
                if (!char.IsWhiteSpace(c) && c != ':' && c != '-' && c != ',')
                {
                    cleaned.Append(c);
                }
            }

            string s = cleaned.ToString();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(2);
            }

            if (s.Length == 0 || (s.Length % 2) != 0)
            {
                throw new FormatException("Hex string must have an even number of hex characters.");
            }

            byte[] result = new byte[s.Length / 2];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = byte.Parse(s.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }
            return result;
        }

        public static IrCodePayload Parse(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
            {
                throw new FormatException("IR payload is empty.");
            }

            if (bytes.Length > MaxPayloadBytes)
            {
                throw new FormatException(
                    string.Format("IR payload is {0} bytes, exceeding maximum of {1} bytes.", bytes.Length, MaxPayloadBytes));
            }

            byte typeByte = bytes[0];
            if (typeByte > 4)
            {
                throw new FormatException(string.Format("Unsupported IR code type: 0x{0:X2}.", typeByte));
            }

            IrCodeType type = (IrCodeType)typeByte;
            if (type == IrCodeType.Disabled)
            {
                IrCodePayload disabled = new IrCodePayload();
                disabled.Type = IrCodeType.Disabled;
                return disabled;
            }

            if (bytes.Length < 6)
            {
                throw new FormatException("IR payload header is truncated.");
            }

            byte duty = bytes[1];
            int freq100 = (bytes[2] << 8) | bytes[3];
            int len1 = (bytes[4] << 8) | bytes[5];

            if (duty < 1 || duty > 99)
            {
                throw new FormatException(string.Format("Invalid duty cycle: {0}%.", duty));
            }
            if (freq100 == 0)
            {
                throw new FormatException("Carrier frequency cannot be zero.");
            }

            IrCodePayload payload = new IrCodePayload();
            payload.Type = type;
            payload.DutyCyclePercent = duty;
            payload.CarrierFrequencyHz = freq100 * 100;

            int offset;
            int len2 = 0;

            if (type == IrCodeType.OneTime)
            {
                offset = 6;
            }
            else
            {
                if (bytes.Length < 8)
                {
                    throw new FormatException("IR payload extended header is truncated.");
                }
                ushort field6 = (ushort)((bytes[6] << 8) | bytes[7]);
                if (type == IrCodeType.Repeat)
                {
                    payload.RepeatDelayCycles = field6;
                }
                else
                {
                    len2 = field6;
                }
                offset = 8;
            }

            int expectedBytes = offset + ((len1 + len2) * 4);
            if (bytes.Length != expectedBytes)
            {
                throw new FormatException(
                    string.Format("IR payload length mismatch: got {0} bytes, expected {1} bytes.", bytes.Length, expectedBytes));
            }

            for (int i = 0; i < len1; i++)
            {
                ushort mark = (ushort)((bytes[offset] << 8) | bytes[offset + 1]);
                ushort space = (ushort)((bytes[offset + 2] << 8) | bytes[offset + 3]);
                payload.Sequence1.Add(new PulsePair(mark, space));
                offset += 4;
            }

            for (int i = 0; i < len2; i++)
            {
                ushort mark = (ushort)((bytes[offset] << 8) | bytes[offset + 1]);
                ushort space = (ushort)((bytes[offset + 2] << 8) | bytes[offset + 3]);
                payload.Sequence2.Add(new PulsePair(mark, space));
                offset += 4;
            }

            return payload;
        }

        public string Describe()
        {
            if (Type == IrCodeType.Disabled)
            {
                return "Disabled (BLE HID)";
            }

            byte[] raw = ToBytes();
            string typeLabel;
            switch (Type)
            {
                case IrCodeType.OneTime:
                    typeLabel = "One-Time (0x01)";
                    break;
                case IrCodeType.Repeat:
                    typeLabel = string.Format("Repeat (0x02, delay {0} cyc / {1:F1} ms)",
                        RepeatDelayCycles,
                        CarrierFrequencyHz > 0 ? (RepeatDelayCycles * 1000.0 / CarrierFrequencyHz) : 0.0);
                    break;
                case IrCodeType.OneTimePlusRepeat:
                    typeLabel = "Intro + Repeat (0x03)";
                    break;
                case IrCodeType.Toggle:
                    typeLabel = "Toggle / Alternating (0x04)";
                    break;
                default:
                    typeLabel = Type.ToString();
                    break;
            }

            return string.Format(
                "Type: {0} | Carrier: {1:F1} kHz | Duty: {2}% | Seq1: {3} pairs | Seq2: {4} pairs | Size: {5}/{6} bytes",
                typeLabel,
                CarrierFrequencyHz / 1000.0,
                DutyCyclePercent,
                Sequence1.Count,
                Sequence2.Count,
                raw.Length,
                MaxPayloadBytes);
        }
    }

    public sealed class IrButtonConfig
    {
        public IrButtonSlot Slot { get; set; }
        public string Label { get; set; }
        public string SourceDescription { get; set; }
        public IrCodePayload Payload { get; set; }

        public bool IsConfigured
        {
            get { return Payload != null && Payload.Type != IrCodeType.Disabled; }
        }

        public static string GetSlotDisplayName(IrButtonSlot slot)
        {
            switch (slot)
            {
                case IrButtonSlot.VolumeUp:
                    return "Volume Up";
                case IrButtonSlot.VolumeDown:
                    return "Volume Down";
                case IrButtonSlot.Power:
                    return "Power";
                case IrButtonSlot.Mute:
                    return "Mute";
                case IrButtonSlot.Input:
                    return "Input";
                case IrButtonSlot.Magic:
                    return "Star / Magic";
                default:
                    return slot.ToString();
            }
        }

        public static byte[] GetKeyIdBytes(IrButtonSlot slot)
        {
            ushort val = (ushort)slot;
            return new byte[]
            {
                (byte)((val >> 8) & 0xFF),
                (byte)(val & 0xFF)
            };
        }
    }

    public sealed class RemoteProfileButtonDto
    {
        public string Slot { get; set; }
        public string SourceDescription { get; set; }
        public string IrCodeHex { get; set; }
    }

    public sealed class RemoteProfile
    {
        public string ProfileName { get; set; }
        public string Notes { get; set; }
        public bool UseMagicKeyForFifthButton { get; set; }
        public List<RemoteProfileButtonDto> Buttons { get; set; }

        public RemoteProfile()
        {
            ProfileName = "Custom Chromecast Remote Profile";
            Buttons = new List<RemoteProfileButtonDto>();
        }
    }
}
