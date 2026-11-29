using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using ChromecastRemoteIR.Database;
using ChromecastRemoteIR.Protocol;
using ChromecastRemoteIR.Storage;

namespace ChromecastRemoteIR.Tests
{
    public static class ProtocolTests
    {
        private static int _passed;
        private static int _failed;

        public static int Main(string[] args)
        {
            RunTest("NEC LG TV Power encoding matches Wireshark capture layout", TestNecLgTvCapture);
            RunTest("Sharp/Denon encoding matches Denon AVR capture layout", TestDenonCapture);
            RunTest("All protocol encoders produce valid round-trippable payloads", TestAllProtocolEncoders);
            RunTest("Pronto Hex conversion (Types 1, 2, 3 and validation)", TestProntoConverter);
            RunTest("Flipper .ir parser (parsed + raw + slot auto-mapping)", TestFlipperIrParser);
            RunTest("JSON RemoteProfile serialization round-trip", TestProfileJsonRoundTrip);
            RunTest("DeviceProfileStore per-MAC persistence round-trip", TestDeviceProfileStore);
            RunTest("Entire built-in IrDatabase validates <= 300 bytes", TestEntireDatabase);

            Console.WriteLine();
            Console.WriteLine(string.Format("Tests complete: {0} passed, {1} failed.", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }

        private static void RunTest(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("[PASS] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("[FAIL] " + name + " -> " + ex.Message);
            }
        }

        private static void Assert(bool cond, string msg)
        {
            if (!cond)
            {
                throw new InvalidOperationException("Assertion failed: " + msg);
            }
        }

        private static void TestNecLgTvCapture()
        {
            // Real LG TV Power capture from Chromecast/G10 HCI snoop: NEC addr=0x04, cmd=0x08
            string capturedHex = "0321017c00220002015700ab0016001600160016001600410016001600160016001600160016001600160016001600410016004100160016001600410016004100160041001600410016004100160016001600160016001600160041001600160016001600160016001600160016004100160041001600410016001600160041001600410016004100160041001605f50157005600160e60";
            IrCodePayload captured = IrCodePayload.Parse(capturedHex);
            Assert(captured.Type == IrCodeType.OneTimePlusRepeat, "Captured type should be OneTimePlusRepeat");
            Assert(captured.Sequence1.Count == 34, "Captured Seq1 should have 34 pairs");
            Assert(captured.Sequence2.Count == 2, "Captured Seq2 should have 2 pairs");

            IrCodePayload encoded = IrProtocolEncoder.EncodeNec(0x04, 0x08);
            byte[] encBytes = encoded.ToBytes();
            Assert(encBytes.Length == 152, "Encoded NEC length should be 152 bytes");
            Assert(encoded.Type == IrCodeType.OneTimePlusRepeat, "Encoded NEC type should be 3");
            Assert(encoded.DutyCyclePercent == 33, "Duty cycle should be 33");
            Assert(encoded.CarrierFrequencyHz == 38000, "Carrier should be 38000 Hz");
            Assert(encoded.Sequence1.Count == 34 && encoded.Sequence2.Count == 2, "Pair counts should match 34 and 2");

            // Check identical bit decisions across all 32 data bits (pairs 1..32)
            for (int i = 1; i <= 32; i++)
            {
                bool capOne = captured.Sequence1[i].SpaceCycles > 40;
                bool encOne = encoded.Sequence1[i].SpaceCycles > 40;
                Assert(capOne == encOne, string.Format("Bit {0} mismatch between capture and encoder", i - 1));
            }
        }

        private static void TestDenonCapture()
        {
            string capturedHex = "0221017c0020123c000c001a000c0040000c001a000c001a000c001a000c0040000c001a000c001a000c001a000c0040000c0040000c0040000c0040000c001a000c001a000c05f4000c001a000c0040000c001a000c001a000c001a000c001a000c0040000c0040000c0040000c001a000c001a000c001a000c001a000c0040000c0040000c05f4";
            IrCodePayload captured = IrCodePayload.Parse(capturedHex);
            Assert(captured.Type == IrCodeType.Repeat, "Captured Denon type should be Repeat");
            Assert(captured.Sequence1.Count == 32, "Captured Denon should have 32 pairs");

            IrCodePayload encoded = IrProtocolEncoder.EncodeSharpDenon(0x02, 0xF1, 0x00);
            Assert(encoded.ToHex() == capturedHex, "Denon Vol+ should match Wireshark capture byte-for-byte");
        }

        private static void TestAllProtocolEncoders()
        {
            List<IrCodePayload> samples = new List<IrCodePayload>();
            samples.Add(IrProtocolEncoder.EncodeNec(0x04, 0x08));
            samples.Add(IrProtocolEncoder.EncodeNecExt(0xEA, 0xC7, 0x17));
            samples.Add(IrProtocolEncoder.EncodeSamsung32(0x07, 0x02));
            samples.Add(IrProtocolEncoder.EncodeSonySirc(12, 0x01, 0x15));
            samples.Add(IrProtocolEncoder.EncodeSonySirc(15, 0x10, 0x12));
            samples.Add(IrProtocolEncoder.EncodeSonySirc(20, 0x1A, 0x15));
            samples.Add(IrProtocolEncoder.EncodeRc5(0x00, 0x0C));
            samples.Add(IrProtocolEncoder.EncodeRc6(0x00, 0x0C));
            samples.Add(IrProtocolEncoder.EncodePanasonicKaseikyo(0x4004, 0x01, 0x00, 0x3D));
            samples.Add(IrProtocolEncoder.EncodeRca(0x0F, 0x2A));
            samples.Add(IrProtocolEncoder.EncodeJvc(0x03, 0x17));
            samples.Add(IrProtocolEncoder.EncodeSharpDenon(0x01, 0x16, 0x02));

            for (int i = 0; i < samples.Count; i++)
            {
                byte[] b = samples[i].ToBytes();
                Assert(b.Length > 6 && b.Length <= IrCodePayload.MaxPayloadBytes, "Payload size out of bounds: " + b.Length);
                IrCodePayload parsed = IrCodePayload.Parse(samples[i].ToHex());
                Assert(parsed.ToHex() == samples[i].ToHex(), "Round-trip hex mismatch at index " + i);
            }

            Assert(samples[6].Type == IrCodeType.Toggle && samples[6].Sequence1.Count > 0 && samples[6].Sequence2.Count > 0, "RC5 must use Toggle type");
            Assert(samples[7].Type == IrCodeType.Toggle && samples[7].Sequence1.Count > 0 && samples[7].Sequence2.Count > 0, "RC6 must use Toggle type");
        }

        private static void TestProntoConverter()
        {
            // Type 1 (one-time)
            string p1 = "0000 006D 0004 0000 0157 00AB 0016 0016 0016 0041 0016 05F5";
            IrCodePayload c1 = ProntoConverter.ParseProntoHex(p1, false, 33);
            Assert(c1.Type == IrCodeType.OneTime && c1.Sequence1.Count == 4, "Pronto Type 1 failed");
            Assert(Math.Abs(c1.CarrierFrequencyHz - 38000) < 400, "Pronto 006D carrier should be ~38 kHz");

            // Type 1 forced to repeat
            IrCodePayload c1r = ProntoConverter.ParseProntoHex(p1, true, 33);
            Assert(c1r.Type == IrCodeType.Repeat && c1r.Sequence1.Count == 4, "Pronto forceRepeat failed");

            // Type 2 (repeat-only)
            string p2 = "0000 006D 0000 0003 0157 0056 0016 0016 0016 0E60";
            IrCodePayload c2 = ProntoConverter.ParseProntoHex(p2, false, 33);
            Assert(c2.Type == IrCodeType.Repeat && c2.Sequence1.Count == 3, "Pronto Type 2 failed");

            // Type 3 (intro + repeat)
            string p3 = "0000 006D 0002 0002 0157 00AB 0016 05F5 0157 0056 0016 0E60";
            IrCodePayload c3 = ProntoConverter.ParseProntoHex(p3, false, 33);
            Assert(c3.Type == IrCodeType.OneTimePlusRepeat && c3.Sequence1.Count == 2 && c3.Sequence2.Count == 2, "Pronto Type 3 failed");

            // Reject invalid format (7000)
            bool threw = false;
            try { ProntoConverter.ParseProntoHex("7000 006D 0001 0000 0010 0010", false, 33); }
            catch (FormatException) { threw = true; }
            Assert(threw, "Pronto non-0000 format should throw");

            // Reject oversized (>73 pairs -> >300 bytes)
            bool threwOversize = false;
            try
            {
                System.Text.StringBuilder big = new System.Text.StringBuilder("0000 006D 0050 0000");
                for (int i = 0; i < 80; i++) big.Append(" 0016 0016");
                ProntoConverter.ParseProntoHex(big.ToString(), false, 33);
            }
            catch (InvalidOperationException) { threwOversize = true; }
            Assert(threwOversize, "Oversized Pronto should throw");
        }

        private static void TestFlipperIrParser()
        {
            string irFile =
                "Filetype: IR signals file\n" +
                "Version: 1\n" +
                "#\n" +
                "name: Power\n" +
                "type: parsed\n" +
                "protocol: NEC\n" +
                "address: 04 00 00 00\n" +
                "command: 08 00 00 00\n" +
                "#\n" +
                "name: Vol_up\n" +
                "type: raw\n" +
                "frequency: 38000\n" +
                "duty_cycle: 0.330000\n" +
                "data: 9000 4500 560 560 560 1690 560 40000\n";

            List<FlipperSignalEntry> entries = FlipperIrParser.Parse(irFile);
            Assert(entries.Count == 2, "Expected 2 Flipper entries");
            Assert(entries[0].SuggestedSlot == IrButtonSlot.Power && entries[0].Payload != null, "Entry 0 should map to Power");
            Assert(entries[1].SuggestedSlot == IrButtonSlot.VolumeUp && entries[1].Payload != null, "Entry 1 should map to VolumeUp");
            Assert(entries[1].Payload.Type == IrCodeType.Repeat, "Vol_up raw should default to Repeat");
        }

        private static void TestProfileJsonRoundTrip()
        {
            RemoteProfile p = new RemoteProfile();
            p.ProfileName = "Living Room";
            p.UseMagicKeyForFifthButton = true;
            RemoteProfileButtonDto dto = new RemoteProfileButtonDto();
            dto.Slot = IrButtonSlot.Power.ToString();
            dto.SourceDescription = "LG TV";
            dto.IrCodeHex = IrProtocolEncoder.EncodeNec(0x04, 0x08).ToHex();
            p.Buttons.Add(dto);

            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(p);
            RemoteProfile p2 = ser.Deserialize<RemoteProfile>(json);

            Assert(p2.ProfileName == "Living Room" && p2.UseMagicKeyForFifthButton, "Profile metadata mismatch");
            Assert(p2.Buttons.Count == 1 && p2.Buttons[0].IrCodeHex == dto.IrCodeHex, "Profile button hex mismatch");
            IrCodePayload decoded = IrCodePayload.Parse(p2.Buttons[0].IrCodeHex);
            Assert(decoded.ToHex() == dto.IrCodeHex, "Profile decoded payload mismatch");
        }

        private static void TestDeviceProfileStore()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "cc_ir_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                DeviceProfileStore store = new DeviceProfileStore(tempDir);
                Assert(DeviceProfileStore.NormalizeMac("70:4f:08:20:4a:55") == "704F08204A55", "MAC normalization failed");
                Assert(store.Load("70:4F:08:20:4A:55") == null, "Missing MAC should return null");

                StoredDeviceProfile p = new StoredDeviceProfile();
                p.MacAddress = "70:4F:08:20:4A:55";
                p.DeviceName = "Google TV Remote";
                p.ModelNumber = "ZTKA-IR57";
                p.UseMagicKeyForFifthButton = true;
                p.IsResetToBleOnly = false;
                RemoteProfileButtonDto btn = new RemoteProfileButtonDto();
                btn.Slot = IrButtonSlot.Power.ToString();
                btn.SourceDescription = "LG (Code 1)";
                btn.IrCodeHex = IrProtocolEncoder.EncodeNec(0x04, 0x08).ToHex();
                p.Buttons.Add(btn);

                store.Save(p);
                StoredDeviceProfile loaded = store.Load("704f08204a55");
                Assert(loaded != null, "Saved profile should load by normalized MAC");
                Assert(loaded.ModelNumber == "ZTKA-IR57" && loaded.UseMagicKeyForFifthButton, "Loaded metadata mismatch");
                Assert(!loaded.IsResetToBleOnly && loaded.Buttons.Count == 1, "Loaded buttons mismatch");
                Assert(loaded.Buttons[0].IrCodeHex == btn.IrCodeHex, "Loaded button IR hex mismatch");

                StoredDeviceProfile reset = new StoredDeviceProfile();
                reset.MacAddress = "70:4F:08:20:4A:55";
                reset.IsResetToBleOnly = true;
                store.Save(reset);
                StoredDeviceProfile loadedReset = store.Load("70:4F:08:20:4A:55");
                Assert(loadedReset != null && loadedReset.IsResetToBleOnly && loadedReset.Buttons.Count == 0, "Reset profile state mismatch");

                store.Delete("70:4F:08:20:4A:55");
                Assert(store.Load("70:4F:08:20:4A:55") == null, "Deleted profile should return null");
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
        }

        private static void TestEntireDatabase()
        {
            IList<IrCodeSet> sets = IrDatabase.GetAllCodeSets();
            Assert(sets.Count >= 40, "Expected at least 40 codesets in built-in database");

            IrButtonSlot[] expected = new IrButtonSlot[]
            {
                IrButtonSlot.Power, IrButtonSlot.VolumeUp, IrButtonSlot.VolumeDown, IrButtonSlot.Mute, IrButtonSlot.Input
            };

            for (int i = 0; i < sets.Count; i++)
            {
                IrCodeSet cs = sets[i];
                for (int s = 0; s < expected.Length; s++)
                {
                    Assert(cs.Codes.ContainsKey(expected[s]), string.Format("{0} missing slot {1}", cs.Id, expected[s]));
                    byte[] raw = cs.Codes[expected[s]].ToBytes();
                    Assert(raw.Length > 6 && raw.Length <= IrCodePayload.MaxPayloadBytes,
                        string.Format("{0} slot {1} invalid length {2}", cs.Id, expected[s], raw.Length));
                    IrCodePayload parsed = IrCodePayload.Parse(raw);
                    Assert(parsed.ToBytes().Length == raw.Length, "Database parse round-trip mismatch");
                }
            }
        }
    }
}
