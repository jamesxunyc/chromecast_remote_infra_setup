using System;
using System.Collections.Generic;

namespace ChromecastRemoteIR.Protocol
{
    public static class IrProtocolEncoder
    {
        public static ushort UsToCycles(double microseconds, int carrierHz)
        {
            if (microseconds <= 0 || carrierHz <= 0)
            {
                return 0;
            }
            long cycles = (long)Math.Round(microseconds * carrierHz / 1000000.0);
            if (cycles < 1) cycles = 1;
            if (cycles > 65535) cycles = 65535;
            return (ushort)cycles;
        }

        public static IrCodePayload EncodeNec(byte address, byte command)
        {
            byte invAddr = (byte)(~address & 0xFF);
            return EncodeNecExt(address, invAddr, command);
        }

        public static IrCodePayload EncodeNecExt(byte addrLo, byte addrHi, byte command)
        {
            byte invCmd = (byte)(~command & 0xFF);
            uint frame = (uint)(addrLo | (addrHi << 8) | (command << 16) | (invCmd << 24));
            return EncodeNecRaw32(frame);
        }

        public static IrCodePayload EncodeNecExt16(ushort address, ushort command)
        {
            uint frame = (uint)((address & 0xFFFF) | ((command & 0xFFFF) << 16));
            return EncodeNecRaw32(frame);
        }

        private static IrCodePayload EncodeNecRaw32(uint frame)
        {
            const int carrierHz = 38000;
            IrCodePayload payload = new IrCodePayload();
            payload.Type = IrCodeType.OneTimePlusRepeat;
            payload.DutyCyclePercent = 33;
            payload.CarrierFrequencyHz = carrierHz;

            double totalUs = 0;
            ushort leaderMark = UsToCycles(9000, carrierHz);
            ushort leaderSpace = UsToCycles(4500, carrierHz);
            payload.Sequence1.Add(new PulsePair(leaderMark, leaderSpace));
            totalUs += 9000 + 4500;

            ushort bitMark = UsToCycles(560, carrierHz);
            ushort zeroSpace = UsToCycles(560, carrierHz);
            ushort oneSpace = UsToCycles(1690, carrierHz);

            for (int i = 0; i < 32; i++)
            {
                bool one = ((frame >> i) & 1U) != 0;
                payload.Sequence1.Add(new PulsePair(bitMark, one ? oneSpace : zeroSpace));
                totalUs += 560 + (one ? 1690 : 560);
            }

            double trailingUs = 108000.0 - totalUs - 560.0;
            if (trailingUs < 20000.0) trailingUs = 40000.0;
            payload.Sequence1.Add(new PulsePair(bitMark, UsToCycles(trailingUs, carrierHz)));

            payload.Sequence2.Add(new PulsePair(UsToCycles(9000, carrierHz), UsToCycles(2250, carrierHz)));
            payload.Sequence2.Add(new PulsePair(bitMark, UsToCycles(96190, carrierHz)));
            return payload;
        }

        public static IrCodePayload EncodeSamsung32(byte address, byte command)
        {
            return EncodeSamsung32Ext(address, address, command);
        }

        public static IrCodePayload EncodeSamsung32Ext(byte addr1, byte addr2, byte command)
        {
            const int carrierHz = 38000;
            byte invCmd = (byte)(~command & 0xFF);
            uint frame = (uint)(addr1 | (addr2 << 8) | (command << 16) | (invCmd << 24));

            IrCodePayload payload = new IrCodePayload();
            payload.Type = IrCodeType.Repeat;
            payload.DutyCyclePercent = 33;
            payload.CarrierFrequencyHz = carrierHz;
            payload.RepeatDelayCycles = UsToCycles(47000, carrierHz);

            payload.Sequence1.Add(new PulsePair(UsToCycles(4500, carrierHz), UsToCycles(4500, carrierHz)));
            ushort bitMark = UsToCycles(560, carrierHz);
            ushort zeroSpace = UsToCycles(560, carrierHz);
            ushort oneSpace = UsToCycles(1690, carrierHz);

            for (int i = 0; i < 32; i++)
            {
                bool one = ((frame >> i) & 1U) != 0;
                payload.Sequence1.Add(new PulsePair(bitMark, one ? oneSpace : zeroSpace));
            }

            payload.Sequence1.Add(new PulsePair(bitMark, UsToCycles(47000, carrierHz)));
            return payload;
        }

        public static IrCodePayload EncodeSonySirc(int bits, int address, int command)
        {
            if (bits != 12 && bits != 15 && bits != 20)
            {
                throw new ArgumentException("Sony SIRC bit count must be 12, 15, or 20.");
            }

            const int carrierHz = 40000;
            IrCodePayload payload = new IrCodePayload();
            payload.Type = IrCodeType.Repeat;
            payload.DutyCyclePercent = 33;
            payload.CarrierFrequencyHz = carrierHz;
            payload.RepeatDelayCycles = 0;

            uint frame = (uint)(command & 0x7F);
            frame |= (uint)((address & ((bits == 15) ? 0xFF : 0x1FFF)) << 7);

            double totalUs = 2400 + 600;
            ushort leaderMark = UsToCycles(2400, carrierHz);
            ushort gapSpace = UsToCycles(600, carrierHz);
            ushort zeroMark = UsToCycles(600, carrierHz);
            ushort oneMark = UsToCycles(1200, carrierHz);

            List<int> marksUs = new List<int>();
            marksUs.Add(2400);
            for (int i = 0; i < bits; i++)
            {
                bool one = ((frame >> i) & 1U) != 0;
                int m = one ? 1200 : 600;
                marksUs.Add(m);
                totalUs += m + 600;
            }
            totalUs -= 600;

            for (int i = 0; i < marksUs.Count; i++)
            {
                ushort markCyc = (i == 0) ? leaderMark : (marksUs[i] == 1200 ? oneMark : zeroMark);
                if (i < marksUs.Count - 1)
                {
                    payload.Sequence1.Add(new PulsePair(markCyc, gapSpace));
                }
                else
                {
                    double trailUs = 45000.0 - totalUs;
                    if (trailUs < 10000.0) trailUs = 20000.0;
                    payload.Sequence1.Add(new PulsePair(markCyc, UsToCycles(trailUs, carrierHz)));
                }
            }

            return payload;
        }

        public static IrCodePayload EncodeRc5(int address, int command)
        {
            const int carrierHz = 36000;
            IrCodePayload payload = new IrCodePayload();
            payload.Type = IrCodeType.Toggle;
            payload.DutyCyclePercent = 33;
            payload.CarrierFrequencyHz = carrierHz;

            BuildRc5Sequence(payload.Sequence1, address, command, 0, carrierHz);
            BuildRc5Sequence(payload.Sequence2, address, command, 1, carrierHz);
            return payload;
        }

        private static void BuildRc5Sequence(List<PulsePair> dest, int address, int command, int toggleBit, int carrierHz)
        {
            // RC5: S1(1), S2(inverted command bit 6), Toggle, 5-bit addr MSB->LSB, 6-bit cmd MSB->LSB
            int s2 = ((command & 0x40) == 0) ? 1 : 0;
            int[] bits = new int[14];
            bits[0] = 1;
            bits[1] = s2;
            bits[2] = toggleBit & 1;
            for (int i = 0; i < 5; i++)
            {
                bits[3 + i] = (address >> (4 - i)) & 1;
            }
            for (int i = 0; i < 6; i++)
            {
                bits[8 + i] = (command >> (5 - i)) & 1;
            }

            // Manchester coding: 1 = space(889) then mark(889); 0 = mark(889) then space(889)
            List<int> halfBits = new List<int>(28);
            for (int i = 0; i < 14; i++)
            {
                if (bits[i] == 1)
                {
                    halfBits.Add(0);
                    halfBits.Add(1);
                }
                else
                {
                    halfBits.Add(1);
                    halfBits.Add(0);
                }
            }

            // Compress consecutive runs starting at first mark (index 1 because bit[0]==1 -> [0,1])
            List<int> durations = new List<int>();
            List<int> levels = new List<int>();
            int idx = 0;
            while (idx < halfBits.Count && halfBits[idx] == 0)
            {
                idx++;
            }

            while (idx < halfBits.Count)
            {
                int lvl = halfBits[idx];
                int count = 0;
                while (idx < halfBits.Count && halfBits[idx] == lvl)
                {
                    count++;
                    idx++;
                }
                levels.Add(lvl);
                durations.Add(count * 889);
            }

            if (levels.Count > 0 && levels[levels.Count - 1] == 1)
            {
                levels.Add(0);
                durations.Add(889);
            }

            int totalUs = 0;
            for (int i = 0; i < durations.Count; i++)
            {
                totalUs += durations[i];
            }

            int trailPad = 114000 - totalUs;
            if (trailPad < 20000) trailPad = 89000;
            if (levels.Count >= 2 && levels[levels.Count - 1] == 0)
            {
                durations[durations.Count - 1] += trailPad;
            }

            for (int i = 0; i + 1 < durations.Count; i += 2)
            {
                dest.Add(new PulsePair(UsToCycles(durations[i], carrierHz), UsToCycles(durations[i + 1], carrierHz)));
            }
        }

        public static IrCodePayload EncodeRc6(int address, int command)
        {
            const int carrierHz = 36000;
            IrCodePayload payload = new IrCodePayload();
            payload.Type = IrCodeType.Toggle;
            payload.DutyCyclePercent = 33;
            payload.CarrierFrequencyHz = carrierHz;

            BuildRc6Sequence(payload.Sequence1, address, command, 0, carrierHz);
            BuildRc6Sequence(payload.Sequence2, address, command, 1, carrierHz);
            return payload;
        }

        private static void BuildRc6Sequence(List<PulsePair> dest, int address, int command, int toggleBit, int carrierHz)
        {
            // RC6 Mode 0: Leader (6T mark, 2T space), Start bit 1 (1T mark, 1T space), 3 mode bits (000),
            // double-width toggle bit (2T per half), 8-bit address MSB->LSB, 8-bit command MSB->LSB.
            const int unit = 444;
            List<int> units = new List<int>();
            List<int> levels = new List<int>();

            // Leader: 6 units mark, 2 units space
            AddRun(levels, units, 1, 6);
            AddRun(levels, units, 0, 2);

            // Start bit = 1 (in RC6, 1 = mark then space)
            AddRc6Bit(levels, units, 1, 1);

            // Mode = 000
            AddRc6Bit(levels, units, 0, 1);
            AddRc6Bit(levels, units, 0, 1);
            AddRc6Bit(levels, units, 0, 1);

            // Toggle bit (2x width)
            AddRc6Bit(levels, units, toggleBit & 1, 2);

            for (int i = 7; i >= 0; i--)
            {
                AddRc6Bit(levels, units, (address >> i) & 1, 1);
            }
            for (int i = 7; i >= 0; i--)
            {
                AddRc6Bit(levels, units, (command >> i) & 1, 1);
            }

            if (levels[levels.Count - 1] == 1)
            {
                AddRun(levels, units, 0, 6);
            }
            else
            {
                units[units.Count - 1] += 6;
            }

            int totalUs = 0;
            for (int i = 0; i < units.Count; i++)
            {
                totalUs += units[i] * unit;
            }
            int extraUs = Math.Max(20000, 107000 - totalUs);
            for (int i = 0; i + 1 < units.Count; i += 2)
            {
                int markUs = units[i] * unit;
                int spaceUs = units[i + 1] * unit;
                if (i + 2 >= units.Count)
                {
                    spaceUs += extraUs;
                }
                dest.Add(new PulsePair(UsToCycles(markUs, carrierHz), UsToCycles(spaceUs, carrierHz)));
            }
        }

        private static void AddRc6Bit(List<int> levels, List<int> units, int bit, int widthUnits)
        {
            if (bit == 1)
            {
                AddRun(levels, units, 1, widthUnits);
                AddRun(levels, units, 0, widthUnits);
            }
            else
            {
                AddRun(levels, units, 0, widthUnits);
                AddRun(levels, units, 1, widthUnits);
            }
        }

        private static void AddRun(List<int> levels, List<int> units, int lvl, int len)
        {
            if (levels.Count > 0 && levels[levels.Count - 1] == lvl)
            {
                units[units.Count - 1] += len;
            }
            else
            {
                levels.Add(lvl);
                units.Add(len);
            }
        }

        public static IrCodePayload EncodePanasonicKaseikyo(ushort oem, byte device, byte subdevice, byte command)
        {
            const int carrierHz = 37000;
            byte b0 = (byte)(oem & 0xFF);
            byte b1 = (byte)((oem >> 8) & 0xFF);
            byte parity = (byte)(((b0 ^ b1) & 0x0F) ^ (((b0 ^ b1) >> 4) & 0x0F));
            byte b2 = (byte)((parity & 0x0F) | ((device & 0x0F) << 4));
            byte b3 = (byte)(((device >> 4) & 0x0F) | ((subdevice & 0x0F) << 4));
            byte b4 = command;
            byte b5 = (byte)(b2 ^ b3 ^ b4);

            byte[] data = new byte[] { b0, b1, b2, b3, b4, b5 };

            IrCodePayload payload = new IrCodePayload();
            payload.Type = IrCodeType.Repeat;
            payload.DutyCyclePercent = 33;
            payload.CarrierFrequencyHz = carrierHz;
            payload.RepeatDelayCycles = UsToCycles(74000, carrierHz);

            payload.Sequence1.Add(new PulsePair(UsToCycles(3500, carrierHz), UsToCycles(1750, carrierHz)));
            ushort bitMark = UsToCycles(432, carrierHz);
            ushort zeroSpace = UsToCycles(432, carrierHz);
            ushort oneSpace = UsToCycles(1296, carrierHz);

            for (int b = 0; b < data.Length; b++)
            {
                for (int i = 0; i < 8; i++)
                {
                    bool one = ((data[b] >> i) & 1) != 0;
                    payload.Sequence1.Add(new PulsePair(bitMark, one ? oneSpace : zeroSpace));
                }
            }

            payload.Sequence1.Add(new PulsePair(bitMark, UsToCycles(74000, carrierHz)));
            return payload;
        }

        public static IrCodePayload EncodeRca(byte address, byte command)
        {
            const int carrierHz = 38000;
            IrCodePayload payload = new IrCodePayload();
            payload.Type = IrCodeType.Repeat;
            payload.DutyCyclePercent = 33;
            payload.CarrierFrequencyHz = carrierHz;
            payload.RepeatDelayCycles = 0;

            payload.Sequence1.Add(new PulsePair(UsToCycles(4000, carrierHz), UsToCycles(4000, carrierHz)));
            ushort bitMark = UsToCycles(500, carrierHz);
            ushort zeroSpace = UsToCycles(1000, carrierHz);
            ushort oneSpace = UsToCycles(2000, carrierHz);

            int addr4 = address & 0x0F;
            int cmd8 = command & 0xFF;
            int invAddr4 = (~addr4) & 0x0F;
            int invCmd8 = (~cmd8) & 0xFF;

            int frame = (addr4 << 20) | (cmd8 << 12) | (invAddr4 << 8) | invCmd8;
            for (int i = 23; i >= 0; i--)
            {
                bool one = ((frame >> i) & 1) != 0;
                payload.Sequence1.Add(new PulsePair(bitMark, one ? oneSpace : zeroSpace));
            }

            payload.Sequence1.Add(new PulsePair(bitMark, UsToCycles(8000, carrierHz)));
            return payload;
        }

        public static IrCodePayload EncodeJvc(byte address, byte command)
        {
            const int carrierHz = 38000;
            IrCodePayload payload = new IrCodePayload();
            payload.Type = IrCodeType.OneTimePlusRepeat;
            payload.DutyCyclePercent = 33;
            payload.CarrierFrequencyHz = carrierHz;

            ushort bitMark = UsToCycles(525, carrierHz);
            ushort zeroSpace = UsToCycles(525, carrierHz);
            ushort oneSpace = UsToCycles(1575, carrierHz);
            ushort frame = (ushort)((address & 0xFF) | ((command & 0xFF) << 8));

            payload.Sequence1.Add(new PulsePair(UsToCycles(8400, carrierHz), UsToCycles(4200, carrierHz)));
            for (int i = 0; i < 16; i++)
            {
                bool one = ((frame >> i) & 1) != 0;
                payload.Sequence1.Add(new PulsePair(bitMark, one ? oneSpace : zeroSpace));
            }
            payload.Sequence1.Add(new PulsePair(bitMark, UsToCycles(22000, carrierHz)));

            for (int i = 0; i < 16; i++)
            {
                bool one = ((frame >> i) & 1) != 0;
                payload.Sequence2.Add(new PulsePair(bitMark, one ? oneSpace : zeroSpace));
            }
            payload.Sequence2.Add(new PulsePair(bitMark, UsToCycles(22000, carrierHz)));
            return payload;
        }

        public static IrCodePayload EncodeSharpDenon(byte address, byte command, byte expansionBits)
        {
            const int carrierHz = 38000;
            IrCodePayload payload = new IrCodePayload();
            payload.Type = IrCodeType.Repeat;
            payload.DutyCyclePercent = 33;
            payload.CarrierFrequencyHz = carrierHz;
            payload.RepeatDelayCycles = UsToCycles(122840, carrierHz);

            ushort bitMark = UsToCycles(316, carrierHz);
            ushort zeroSpace = UsToCycles(684, carrierHz);
            ushort oneSpace = UsToCycles(1684, carrierHz);
            ushort gapSpace = UsToCycles(40105, carrierHz);

            // 15 bits LSB-first: 5-bit address, 8-bit command, 2-bit expansion
            int frame1 = (address & 0x1F) | ((command & 0xFF) << 5) | ((expansionBits & 0x03) << 13);
            int frame2 = (address & 0x1F) | (((~command) & 0xFF) << 5) | (((~expansionBits) & 0x03) << 13);

            for (int i = 0; i < 15; i++)
            {
                bool one = ((frame1 >> i) & 1) != 0;
                payload.Sequence1.Add(new PulsePair(bitMark, one ? oneSpace : zeroSpace));
            }
            payload.Sequence1.Add(new PulsePair(bitMark, gapSpace));

            for (int i = 0; i < 15; i++)
            {
                bool one = ((frame2 >> i) & 1) != 0;
                payload.Sequence1.Add(new PulsePair(bitMark, one ? oneSpace : zeroSpace));
            }
            payload.Sequence1.Add(new PulsePair(bitMark, gapSpace));
            return payload;
        }

        public static IrCodePayload EncodeRawMicros(int carrierHz, byte dutyPercent, int[] introUs, int[] repeatUs, bool repeatOnly)
        {
            if (carrierHz < 10000 || carrierHz > 100000)
            {
                throw new ArgumentException("Carrier frequency must be between 10 kHz and 100 kHz.");
            }

            List<PulsePair> introPairs = MicrosToPairs(introUs, carrierHz);
            List<PulsePair> repeatPairs = MicrosToPairs(repeatUs, carrierHz);

            IrCodePayload payload = new IrCodePayload();
            payload.CarrierFrequencyHz = carrierHz;
            payload.DutyCyclePercent = dutyPercent;

            if (introPairs.Count > 0 && repeatPairs.Count > 0)
            {
                payload.Type = IrCodeType.OneTimePlusRepeat;
                payload.Sequence1 = introPairs;
                payload.Sequence2 = repeatPairs;
            }
            else if (repeatPairs.Count > 0)
            {
                payload.Type = IrCodeType.Repeat;
                payload.Sequence1 = repeatPairs;
            }
            else if (introPairs.Count > 0)
            {
                payload.Type = repeatOnly ? IrCodeType.Repeat : IrCodeType.OneTime;
                payload.Sequence1 = introPairs;
            }
            else
            {
                throw new ArgumentException("Raw IR timing sequence is empty.");
            }

            return payload;
        }

        private static List<PulsePair> MicrosToPairs(int[] micros, int carrierHz)
        {
            List<PulsePair> pairs = new List<PulsePair>();
            if (micros == null || micros.Length == 0)
            {
                return pairs;
            }

            for (int i = 0; i < micros.Length; i += 2)
            {
                int markUs = micros[i];
                int spaceUs = (i + 1 < micros.Length) ? micros[i + 1] : 20000;
                pairs.Add(new PulsePair(UsToCycles(markUs, carrierHz), UsToCycles(spaceUs, carrierHz)));
            }
            return pairs;
        }
    }
}
