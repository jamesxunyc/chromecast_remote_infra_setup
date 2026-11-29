using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChromecastRemoteIR.Protocol
{
    public static class ProntoConverter
    {
        public static IrCodePayload ParseProntoHex(string prontoHex, bool forceRepeat, byte dutyCyclePercent)
        {
            if (string.IsNullOrWhiteSpace(prontoHex))
            {
                throw new FormatException("Pronto Hex input is empty.");
            }

            List<ushort> words = ParseWords(prontoHex);
            if (words.Count < 4)
            {
                throw new FormatException("Pronto Hex must contain at least the 4-word header.");
            }

            ushort format = words[0];
            if (format != 0x0000)
            {
                throw new FormatException(string.Format("Only raw learned Pronto format (0000) is supported; got {0:X4}.", format));
            }

            ushort freqDivider = words[1];
            if (freqDivider == 0)
            {
                throw new FormatException("Pronto frequency divider cannot be zero.");
            }

            int seq1Pairs = words[2];
            int seq2Pairs = words[3];
            int expectedWords = 4 + (seq1Pairs * 2) + (seq2Pairs * 2);

            if (words.Count != expectedWords)
            {
                throw new FormatException(
                    string.Format("Pronto Hex word count mismatch: expected {0} words (header + {1} + {2} pairs), got {3}.",
                        expectedWords, seq1Pairs, seq2Pairs, words.Count));
            }

            if (seq1Pairs == 0 && seq2Pairs == 0)
            {
                throw new FormatException("Pronto Hex contains zero burst pairs.");
            }

            // Pronto carrier frequency = 1,000,000 / (freqDivider * 0.241246)
            int carrierHz = (int)Math.Round(1000000.0 / (freqDivider * 0.241246));

            IrCodePayload payload = new IrCodePayload();
            payload.CarrierFrequencyHz = carrierHz;
            payload.DutyCyclePercent = dutyCyclePercent;

            int idx = 4;
            if (seq1Pairs > 0 && seq2Pairs > 0)
            {
                payload.Type = IrCodeType.OneTimePlusRepeat;
                for (int i = 0; i < seq1Pairs; i++)
                {
                    payload.Sequence1.Add(new PulsePair(words[idx], words[idx + 1]));
                    idx += 2;
                }
                for (int i = 0; i < seq2Pairs; i++)
                {
                    payload.Sequence2.Add(new PulsePair(words[idx], words[idx + 1]));
                    idx += 2;
                }
            }
            else if (seq1Pairs == 0 && seq2Pairs > 0)
            {
                payload.Type = IrCodeType.Repeat;
                payload.RepeatDelayCycles = 0;
                for (int i = 0; i < seq2Pairs; i++)
                {
                    payload.Sequence1.Add(new PulsePair(words[idx], words[idx + 1]));
                    idx += 2;
                }
            }
            else
            {
                payload.Type = forceRepeat ? IrCodeType.Repeat : IrCodeType.OneTime;
                payload.RepeatDelayCycles = 0;
                for (int i = 0; i < seq1Pairs; i++)
                {
                    payload.Sequence1.Add(new PulsePair(words[idx], words[idx + 1]));
                    idx += 2;
                }
            }

            // Validate size <= 300 bytes
            payload.ToBytes();
            return payload;
        }

        private static List<ushort> ParseWords(string prontoHex)
        {
            string trimmed = prontoHex.Trim();
            string[] tokens = trimmed.Split(new char[] { ' ', '\t', '\r', '\n', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            List<ushort> words = new List<ushort>();

            if (tokens.Length == 1 && tokens[0].Length > 4 && (tokens[0].Length % 4) == 0)
            {
                string blob = tokens[0];
                for (int i = 0; i < blob.Length; i += 4)
                {
                    words.Add(ushort.Parse(blob.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                }
                return words;
            }

            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i];
                if (tok.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    tok = tok.Substring(2);
                }
                words.Add(ushort.Parse(tok, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            }
            return words;
        }
    }
}
