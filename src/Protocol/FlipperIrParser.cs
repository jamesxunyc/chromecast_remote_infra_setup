using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChromecastRemoteIR.Protocol
{
    public sealed class FlipperSignalEntry
    {
        public string Name { get; set; }
        public string SignalType { get; set; }
        public string Protocol { get; set; }
        public IrButtonSlot? SuggestedSlot { get; set; }
        public IrCodePayload Payload { get; set; }
        public string ParseError { get; set; }

        public string Summary
        {
            get
            {
                if (!string.IsNullOrEmpty(ParseError))
                {
                    return string.Format("{0} [Unsupported: {1}]", Name, ParseError);
                }
                string slotText = SuggestedSlot.HasValue ? IrButtonConfig.GetSlotDisplayName(SuggestedSlot.Value) : "Unmapped";
                string protoText = string.IsNullOrEmpty(Protocol) ? SignalType : Protocol;
                return string.Format("{0} ({1}) -> {2}", Name, protoText, slotText);
            }
        }
    }

    public static class FlipperIrParser
    {
        public static List<FlipperSignalEntry> Parse(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new FormatException("Flipper .ir file content is empty.");
            }

            List<FlipperSignalEntry> results = new List<FlipperSignalEntry>();
            string[] lines = content.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);

            Dictionary<string, string> current = null;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#"))
                {
                    if (current != null && current.ContainsKey("name"))
                    {
                        results.Add(BuildEntry(current));
                        current = null;
                    }
                    continue;
                }

                if (line.StartsWith("Filetype:", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("Version:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                int colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, colon).Trim().ToLowerInvariant();
                string val = line.Substring(colon + 1).Trim();

                if (key == "name")
                {
                    if (current != null && current.ContainsKey("name"))
                    {
                        results.Add(BuildEntry(current));
                    }
                    current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }

                if (current != null)
                {
                    current[key] = val;
                }
            }

            if (current != null && current.ContainsKey("name"))
            {
                results.Add(BuildEntry(current));
            }

            return results;
        }

        private static FlipperSignalEntry BuildEntry(Dictionary<string, string> fields)
        {
            FlipperSignalEntry entry = new FlipperSignalEntry();
            entry.Name = fields.ContainsKey("name") ? fields["name"] : "Unnamed";
            entry.SignalType = fields.ContainsKey("type") ? fields["type"] : "";
            entry.Protocol = fields.ContainsKey("protocol") ? fields["protocol"] : "";
            entry.SuggestedSlot = SuggestButtonSlot(entry.Name);

            try
            {
                if (string.Equals(entry.SignalType, "raw", StringComparison.OrdinalIgnoreCase))
                {
                    int freq = fields.ContainsKey("frequency") ? int.Parse(fields["frequency"], CultureInfo.InvariantCulture) : 38000;
                    double dutyFrac = fields.ContainsKey("duty_cycle") ? double.Parse(fields["duty_cycle"], CultureInfo.InvariantCulture) : 0.33;
                    byte dutyPct = (byte)Math.Max(1, Math.Min(99, (int)Math.Round(dutyFrac * 100.0)));
                    string dataStr = fields.ContainsKey("data") ? fields["data"] : "";
                    string[] parts = dataStr.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    int[] micros = new int[parts.Length];
                    for (int i = 0; i < parts.Length; i++)
                    {
                        micros[i] = int.Parse(parts[i], CultureInfo.InvariantCulture);
                    }
                    bool repeatHint = entry.SuggestedSlot == IrButtonSlot.VolumeUp || entry.SuggestedSlot == IrButtonSlot.VolumeDown;
                    entry.Payload = IrProtocolEncoder.EncodeRawMicros(freq, dutyPct, micros, null, repeatHint);
                    entry.Payload.ToBytes();
                }
                else if (string.Equals(entry.SignalType, "parsed", StringComparison.OrdinalIgnoreCase))
                {
                    uint addr = ParseHexFields(fields.ContainsKey("address") ? fields["address"] : "00");
                    uint cmd = ParseHexFields(fields.ContainsKey("command") ? fields["command"] : "00");
                    entry.Payload = EncodeParsedProtocol(entry.Protocol, addr, cmd);
                    entry.Payload.ToBytes();
                }
                else
                {
                    entry.ParseError = "Unknown signal type '" + entry.SignalType + "'";
                }
            }
            catch (Exception ex)
            {
                entry.ParseError = ex.Message;
            }

            return entry;
        }

        private static uint ParseHexFields(string hexField)
        {
            string[] bytes = hexField.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            uint val = 0;
            for (int i = 0; i < bytes.Length && i < 4; i++)
            {
                uint b = uint.Parse(bytes[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                val |= (b << (i * 8));
            }
            return val;
        }

        private static IrCodePayload EncodeParsedProtocol(string protocol, uint address, uint command)
        {
            string p = (protocol ?? "").Trim().ToUpperInvariant();
            if (p == "NEC")
            {
                return IrProtocolEncoder.EncodeNec((byte)(address & 0xFF), (byte)(command & 0xFF));
            }
            if (p == "NECEXT" || p == "NEC42" || p == "NEC42EXT")
            {
                return IrProtocolEncoder.EncodeNecExt((byte)(address & 0xFF), (byte)((address >> 8) & 0xFF), (byte)(command & 0xFF));
            }
            if (p == "SAMSUNG32")
            {
                return IrProtocolEncoder.EncodeSamsung32Ext((byte)(address & 0xFF), (byte)((address >> 8) & 0xFF), (byte)(command & 0xFF));
            }
            if (p == "SIRC")
            {
                return IrProtocolEncoder.EncodeSonySirc(12, (int)(address & 0x1F), (int)(command & 0x7F));
            }
            if (p == "SIRC15")
            {
                return IrProtocolEncoder.EncodeSonySirc(15, (int)(address & 0xFF), (int)(command & 0x7F));
            }
            if (p == "SIRC20")
            {
                return IrProtocolEncoder.EncodeSonySirc(20, (int)(address & 0x1FFF), (int)(command & 0x7F));
            }
            if (p == "RC5" || p == "RC5X")
            {
                return IrProtocolEncoder.EncodeRc5((int)(address & 0x1F), (int)(command & 0x7F));
            }
            if (p == "RC6")
            {
                return IrProtocolEncoder.EncodeRc6((int)(address & 0xFF), (int)(command & 0xFF));
            }
            if (p == "KASEIKYO")
            {
                ushort oem = (ushort)(address & 0xFFFF);
                byte dev = (byte)((address >> 16) & 0xFF);
                byte sub = (byte)((address >> 24) & 0xFF);
                return IrProtocolEncoder.EncodePanasonicKaseikyo(oem, dev, sub, (byte)(command & 0xFF));
            }
            if (p == "RCA")
            {
                return IrProtocolEncoder.EncodeRca((byte)(address & 0x0F), (byte)(command & 0xFF));
            }
            throw new NotSupportedException("Unsupported Flipper IR protocol: " + protocol);
        }

        public static IrButtonSlot? SuggestButtonSlot(string signalName)
        {
            string n = (signalName ?? "").Trim().ToLowerInvariant().Replace("-", "_").Replace(" ", "_");
            if (n == "power" || n == "pwr" || n == "power_toggle" || n.Contains("power"))
            {
                return IrButtonSlot.Power;
            }
            if (n == "vol_up" || n == "volume_up" || n == "vol+" || n.Contains("vol_up") || n.Contains("volume_up") || n.Contains("volup"))
            {
                return IrButtonSlot.VolumeUp;
            }
            if (n == "vol_dn" || n == "vol_down" || n == "volume_down" || n == "vol-" || n.Contains("vol_dn") || n.Contains("vol_down") || n.Contains("volume_down") || n.Contains("voldn"))
            {
                return IrButtonSlot.VolumeDown;
            }
            if (n == "mute" || n.Contains("mute"))
            {
                return IrButtonSlot.Mute;
            }
            if (n == "input" || n == "source" || n == "av" || n.Contains("input") || n.Contains("source"))
            {
                return IrButtonSlot.Input;
            }
            return null;
        }
    }
}
