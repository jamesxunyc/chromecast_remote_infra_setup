using System;
using System.Collections.Generic;
using ChromecastRemoteIR.Protocol;

namespace ChromecastRemoteIR.Database
{
    public enum IrDeviceCategory
    {
        TV,
        Soundbar,
        AVReceiver,
        Projector
    }

    public sealed class IrCodeSet
    {
        public string Id { get; set; }
        public string Brand { get; set; }
        public IrDeviceCategory Category { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public Dictionary<IrButtonSlot, IrCodePayload> Codes { get; set; }

        public IrCodeSet(string id, string brand, IrDeviceCategory category, string name, string description)
        {
            Id = id;
            Brand = brand;
            Category = category;
            Name = name;
            Description = description;
            Codes = new Dictionary<IrButtonSlot, IrCodePayload>();
        }

        public string CategoryDisplay
        {
            get
            {
                switch (Category)
                {
                    case IrDeviceCategory.TV:
                        return "TV";
                    case IrDeviceCategory.Soundbar:
                        return "Soundbar";
                    case IrDeviceCategory.AVReceiver:
                        return "AV Receiver";
                    case IrDeviceCategory.Projector:
                        return "Projector / Monitor";
                    default:
                        return Category.ToString();
                }
            }
        }
    }

    public static class IrDatabase
    {
        private static List<IrCodeSet> _allCodeSets;

        public static IList<IrCodeSet> GetAllCodeSets()
        {
            if (_allCodeSets == null)
            {
                _allCodeSets = BuildDatabase();
            }
            return _allCodeSets.AsReadOnly();
        }

        public static List<string> GetBrands(IrDeviceCategory? categoryFilter, string searchText)
        {
            IList<IrCodeSet> all = GetAllCodeSets();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> brands = new List<string>();
            string query = (searchText ?? "").Trim();

            for (int i = 0; i < all.Count; i++)
            {
                IrCodeSet cs = all[i];
                if (categoryFilter.HasValue && cs.Category != categoryFilter.Value)
                {
                    continue;
                }
                if (query.Length > 0 && cs.Brand.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                if (seen.Add(cs.Brand))
                {
                    brands.Add(cs.Brand);
                }
            }

            brands.Sort(StringComparer.OrdinalIgnoreCase);
            return brands;
        }

        public static List<IrCodeSet> GetCodeSetsForBrand(string brand, IrDeviceCategory? categoryFilter)
        {
            IList<IrCodeSet> all = GetAllCodeSets();
            List<IrCodeSet> list = new List<IrCodeSet>();
            for (int i = 0; i < all.Count; i++)
            {
                IrCodeSet cs = all[i];
                if (!string.Equals(cs.Brand, brand, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (categoryFilter.HasValue && cs.Category != categoryFilter.Value)
                {
                    continue;
                }
                list.Add(cs);
            }
            return list;
        }

        private static List<IrCodeSet> BuildDatabase()
        {
            List<IrCodeSet> list = new List<IrCodeSet>();

            // ==================== TVs ====================
            list.Add(MakeSamsungTv("samsung-tv-1", "Samsung", IrDeviceCategory.TV, "Code 1 (Standard Samsung32 0x07)", "Most Samsung LED/QLED/OLED/Frame TVs", 0x07, 0x02, 0x07, 0x0B, 0x0F, 0x01));
            list.Add(MakeSamsungTv("samsung-tv-2", "Samsung", IrDeviceCategory.TV, "Code 2 (Alt Power Discrete)", "Samsung commercial / older LCD TVs", 0x07, 0xE6, 0x07, 0x0B, 0x0F, 0x01));

            list.Add(MakeNecSet("lg-tv-1", "LG", IrDeviceCategory.TV, "Code 1 (Standard NEC 0x04)", "Most LG webOS / OLED / NanoCell / LCD TVs", 0x04, 0x08, 0x02, 0x03, 0x09, 0x0B));
            list.Add(MakeNecSet("lg-tv-2", "LG", IrDeviceCategory.TV, "Code 2 (NEC Ext 0x04/0xFB)", "Alternate LG TVs and Smart Monitors", 0x04, 0x08, 0x02, 0x03, 0x09, 0x5B));

            list.Add(MakeSonySircSet("sony-tv-1", "Sony", IrDeviceCategory.TV, "Code 1 (SIRC-12 Addr 1)", "Most Sony Bravia / Trinitron TVs", 12, 0x01, 0x15, 0x12, 0x13, 0x14, 0x25));
            list.Add(MakeSonySircSet("sony-tv-2", "Sony", IrDeviceCategory.TV, "Code 2 (SIRC-15 Addr 1)", "Newer Sony Bravia 4K/XR TVs", 15, 0x01, 0x15, 0x12, 0x13, 0x14, 0x25));

            list.Add(MakeNecExtSet("tcl-tv-1", "TCL", IrDeviceCategory.TV, "Code 1 (TCL Roku TV 0xEA/0xC7)", "TCL Roku TV models", 0xEA, 0xC7, 0x17, 0x0F, 0x10, 0x20, 0x1B));
            list.Add(MakeNecExtSet("tcl-tv-2", "TCL", IrDeviceCategory.TV, "Code 2 (TCL Google/Android TV 0x04)", "TCL Google TV / Android TV series", 0x04, 0xFB, 0x08, 0x02, 0x03, 0x09, 0x0B));
            list.Add(MakeRcaSet("tcl-tv-3", "TCL", IrDeviceCategory.TV, "Code 3 (RCA-style Addr 0xF)", "Legacy TCL / Thomson TVs", 0x0F, 0x2A, 0x2E, 0x2F, 0x3F, 0x2B));

            list.Add(MakeNecExtSet("hisense-tv-1", "Hisense", IrDeviceCategory.TV, "Code 1 (Hisense VIDAA / Google TV 0x04/0xBF)", "Hisense ULED / Android / Google TVs", 0x04, 0xBF, 0x0D, 0x44, 0x43, 0x0E, 0x12));
            list.Add(MakeNecExtSet("hisense-tv-2", "Hisense", IrDeviceCategory.TV, "Code 2 (Hisense Roku TV 0xEA/0xC7)", "Hisense Roku TV models", 0xEA, 0xC7, 0x17, 0x0F, 0x10, 0x20, 0x1B));
            list.Add(MakeNecExtSet("hisense-tv-3", "Hisense", IrDeviceCategory.TV, "Code 3 (Hisense NEC 0x00/0xBF)", "Alternate Hisense models", 0x00, 0xBF, 0x0D, 0x44, 0x43, 0x0E, 0x12));

            list.Add(MakeNecSet("vizio-tv-1", "Vizio", IrDeviceCategory.TV, "Code 1 (Standard NEC 0x04)", "Most Vizio SmartCast / D / M / P / OLED TVs", 0x04, 0x08, 0x02, 0x03, 0x09, 0x98));
            list.Add(MakeNecSet("vizio-tv-2", "Vizio", IrDeviceCategory.TV, "Code 2 (Vizio Alt Input 0x0B)", "Older Vizio E / M series TVs", 0x04, 0x08, 0x02, 0x03, 0x09, 0x0B));

            list.Add(MakePanasonicSet("panasonic-tv-1", "Panasonic", IrDeviceCategory.TV, "Code 1 (Kaseikyo 0x4004 / Dev 1)", "Most Panasonic Viera OLED / Plasma / LCD TVs", 0x4004, 0x01, 0x00, 0x3D, 0x20, 0x21, 0x32, 0x05));

            list.Add(MakeRc6Set("philips-tv-1", "Philips", IrDeviceCategory.TV, "Code 1 (RC6 Addr 0)", "Most modern Philips Ambilight / Roku / Google TVs", 0x00, 0x0C, 0x10, 0x11, 0x0D, 0x38));
            list.Add(MakeRc5Set("philips-tv-2", "Philips", IrDeviceCategory.TV, "Code 2 (RC5 Addr 0)", "Classic Philips / Magnavox TVs", 0x00, 0x0C, 0x10, 0x11, 0x0D, 0x38));

            list.Add(MakeSharpSet("sharp-tv-1", "Sharp", IrDeviceCategory.TV, "Code 1 (Sharp Aquos 15-bit)", "Most Sharp Aquos TVs", 0x01, 0x16, 0x14, 0x15, 0x17, 0x13));
            list.Add(MakeNecExtSet("sharp-tv-2", "Sharp", IrDeviceCategory.TV, "Code 2 (Sharp Roku TV 0xEA/0xC7)", "Sharp Roku TV models", 0xEA, 0xC7, 0x17, 0x0F, 0x10, 0x20, 0x1B));
            list.Add(MakeNecSet("sharp-tv-3", "Sharp", IrDeviceCategory.TV, "Code 3 (Sharp Hisense-built NEC)", "Hisense-manufactured Sharp TVs", 0x04, 0x08, 0x02, 0x03, 0x09, 0x0B));

            list.Add(MakeNecSet("toshiba-tv-1", "Toshiba", IrDeviceCategory.TV, "Code 1 (Toshiba NEC 0x40)", "Most Toshiba Regza / Fire TVs", 0x40, 0x12, 0x1A, 0x1E, 0x10, 0x0F));
            list.Add(MakeNecExtSet("toshiba-tv-2", "Toshiba", IrDeviceCategory.TV, "Code 2 (Toshiba Fire TV 0x40/0xBF)", "Toshiba Fire TV Edition", 0x40, 0xBF, 0x12, 0x1A, 0x1E, 0x10, 0x0F));

            list.Add(MakeNecExtSet("roku-tv-1", "Roku TV", IrDeviceCategory.TV, "Code 1 (Standard Roku TV 0xEA/0xC7)", "Roku-branded, ONN, Element, Philips Roku TVs", 0xEA, 0xC7, 0x17, 0x0F, 0x10, 0x20, 0x1B));

            list.Add(MakeNecExtSet("insignia-tv-1", "Insignia", IrDeviceCategory.TV, "Code 1 (Insignia Fire TV / NEC 0x05/0x86)", "Insignia Fire TV & standard LED TVs", 0x05, 0x86, 0x0F, 0x1A, 0x1E, 0x1B, 0x0C));
            list.Add(MakeNecExtSet("insignia-tv-2", "Insignia", IrDeviceCategory.TV, "Code 2 (Insignia Roku TV 0xEA/0xC7)", "Insignia Roku TV models", 0xEA, 0xC7, 0x17, 0x0F, 0x10, 0x20, 0x1B));

            list.Add(MakeNecSet("sceptre-tv-1", "Sceptre", IrDeviceCategory.TV, "Code 1 (Sceptre NEC 0x00)", "Sceptre U / E / X series TVs", 0x00, 0x12, 0x02, 0x03, 0x09, 0x0B));
            list.Add(MakeNecSet("westinghouse-tv-1", "Westinghouse", IrDeviceCategory.TV, "Code 1 (Westinghouse NEC 0x00)", "Westinghouse LED TVs", 0x00, 0x08, 0x02, 0x03, 0x09, 0x0B));
            list.Add(MakeNecExtSet("element-tv-1", "Element", IrDeviceCategory.TV, "Code 1 (Element Roku/Fire TV)", "Element Roku & LED TVs", 0xEA, 0xC7, 0x17, 0x0F, 0x10, 0x20, 0x1B));
            list.Add(MakeRc5Set("magnavox-tv-1", "Magnavox", IrDeviceCategory.TV, "Code 1 (RC5 Addr 0)", "Magnavox LCD / LED TVs", 0x00, 0x0C, 0x10, 0x11, 0x0D, 0x38));
            list.Add(MakeRcaSet("rca-tv-1", "RCA", IrDeviceCategory.TV, "Code 1 (RCA Addr 0xF)", "RCA / Proscan TVs", 0x0F, 0x2A, 0x2E, 0x2F, 0x3F, 0x2B));
            list.Add(MakeJvcSet("jvc-tv-1", "JVC", IrDeviceCategory.TV, "Code 1 (JVC Addr 0x03)", "JVC Emerald / LT TVs", 0x03, 0x17, 0x1E, 0x1F, 0x1C, 0x13));
            list.Add(MakeNecSet("hitachi-tv-1", "Hitachi", IrDeviceCategory.TV, "Code 1 (Hitachi NEC 0x50)", "Hitachi LCD / Roku TVs", 0x50, 0x17, 0x12, 0x15, 0x10, 0x16));
            list.Add(MakeNecSet("pioneer-tv-1", "Pioneer", IrDeviceCategory.TV, "Code 1 (Pioneer Kuro / Fire TV NEC 0xAA)", "Pioneer Plasma & Fire TVs", 0xAA, 0x1C, 0x0A, 0x0B, 0x09, 0x1B));
            list.Add(MakeNecSet("xiaomi-tv-1", "Xiaomi / Mi TV", IrDeviceCategory.TV, "Code 1 (Mi TV NEC 0x04)", "Xiaomi Mi TV / Redmi TV", 0x04, 0x08, 0x02, 0x03, 0x09, 0x0B));

            // ==================== Soundbars ====================
            list.Add(MakeNecExtSet("sonos-sb-1", "Sonos", IrDeviceCategory.Soundbar, "Code 1 (Sonos NEC-style 0x80/0x7F)", "Sonos Beam / Arc / Ray (IR-capable models)", 0x80, 0x7F, 0x12, 0x1A, 0x1E, 0x10, 0x0F));
            list.Add(MakeSamsungTv("samsung-sb-1", "Samsung", IrDeviceCategory.Soundbar, "Code 1 (Samsung Soundbar 0x2C)", "Samsung HW-Q / HW-S / HW-T / HW-A Soundbars", 0x2C, 0x02, 0x07, 0x0B, 0x0F, 0x01));
            list.Add(MakeNecExtSet("lg-sb-1", "LG", IrDeviceCategory.Soundbar, "Code 1 (LG Soundbar 0x2C/0xD3)", "LG SN / SP / S / SK Soundbars", 0x2C, 0xD3, 0x08, 0x02, 0x03, 0x09, 0x0B));
            list.Add(MakeSonySircSet("sony-sb-1", "Sony", IrDeviceCategory.Soundbar, "Code 1 (Sony Soundbar SIRC-15 Addr 0x10)", "Sony HT-S / HT-A / HT-G Soundbars", 15, 0x10, 0x15, 0x12, 0x13, 0x14, 0x25));
            list.Add(MakeNecSet("vizio-sb-1", "Vizio", IrDeviceCategory.Soundbar, "Code 1 (Vizio Soundbar NEC 0x04)", "Vizio V / M / SB / Elevate Soundbars", 0x04, 0x08, 0x02, 0x03, 0x09, 0x0B));
            list.Add(MakeNecExtSet("bose-sb-1", "Bose", IrDeviceCategory.Soundbar, "Code 1 (Bose Soundbar 0xBA/0x45)", "Bose Solo / Smart Soundbar / Cinemate", 0xBA, 0x45, 0x4C, 0x03, 0x02, 0x01, 0x0F));
            list.Add(MakeNecSet("jbl-sb-1", "JBL", IrDeviceCategory.Soundbar, "Code 1 (JBL Bar NEC 0x00)", "JBL Bar 2.0 / 5.0 / 9.1 / 1000", 0x00, 0x01, 0x02, 0x03, 0x04, 0x05));
            list.Add(MakeNecExtSet("polk-sb-1", "Polk Audio", IrDeviceCategory.Soundbar, "Code 1 (Polk Signa / MagniFi NEC)", "Polk Audio Signa & MagniFi Soundbars", 0x82, 0x7D, 0x12, 0x1A, 0x1E, 0x10, 0x0F));
            list.Add(MakeNecExtSet("yamaha-sb-1", "Yamaha", IrDeviceCategory.Soundbar, "Code 1 (Yamaha YAS/SR Soundbar 0x78)", "Yamaha YAS-109 / YAS-209 / SR-B20A", 0x78, 0x87, 0x0F, 0x1E, 0x1F, 0x1C, 0x14));
            list.Add(MakeNecExtSet("klipsch-sb-1", "Klipsch", IrDeviceCategory.Soundbar, "Code 1 (Klipsch Cinema / R-series)", "Klipsch Cinema / Bar series", 0x01, 0xFE, 0x08, 0x02, 0x03, 0x09, 0x0B));
            list.Add(MakeNecExtSet("roku-sb-1", "Roku Streambar", IrDeviceCategory.Soundbar, "Code 1 (Roku Streambar 0xEA/0xC7)", "Roku Streambar / Streambar Pro", 0xEA, 0xC7, 0x17, 0x0F, 0x10, 0x20, 0x1B));

            // ==================== AV Receivers ====================
            list.Add(MakeDenonSet("denon-avr-1", "Denon", IrDeviceCategory.AVReceiver, "Code 1 (Denon Sharp/15-bit Addr 2)", "Denon AVR-S / AVR-X series receivers (verified capture)", 0x02, 0xE1, 0xF1, 0xF2, 0xF0, 0xE5));
            list.Add(MakePanasonicSet("denon-avr-2", "Denon", IrDeviceCategory.AVReceiver, "Code 2 (Denon Kaseikyo 0x2A4C)", "Newer Denon AVR Main Zone Kaseikyo", 0x2A4C, 0x02, 0x08, 0x01, 0x02, 0x03, 0x04, 0x05));
            list.Add(MakeRc5Set("marantz-avr-1", "Marantz", IrDeviceCategory.AVReceiver, "Code 1 (Marantz RC5 Addr 16)", "Marantz NR / SR / Cinema AV Receivers", 0x10, 0x0C, 0x10, 0x11, 0x0D, 0x3F));
            list.Add(MakeNecExtSet("yamaha-avr-1", "Yamaha", IrDeviceCategory.AVReceiver, "Code 1 (Yamaha AVR NEC 0x7A/0x85)", "Yamaha RX-V / RX-A Aventage Receivers", 0x7A, 0x85, 0x1D, 0x1A, 0x1B, 0x1C, 0x14));
            list.Add(MakeNecExtSet("onkyo-avr-1", "Onkyo", IrDeviceCategory.AVReceiver, "Code 1 (Onkyo AVR NEC 0xD2/0x6C)", "Onkyo TX-NR / TX-SR Receivers", 0xD2, 0x6C, 0x04, 0x02, 0x03, 0x05, 0x0B));
            list.Add(MakeNecSet("pioneer-avr-1", "Pioneer", IrDeviceCategory.AVReceiver, "Code 1 (Pioneer VSX NEC 0xA5)", "Pioneer VSX / Elite AV Receivers", 0xA5, 0x1C, 0x0A, 0x0B, 0x12, 0x1B));
            list.Add(MakeNecExtSet("hk-avr-1", "Harman Kardon", IrDeviceCategory.AVReceiver, "Code 1 (Harman Kardon AVR 0x80/0x70)", "Harman Kardon AVR series", 0x80, 0x70, 0x9F, 0xC7, 0xC8, 0xC1, 0xCE));

            // ==================== Projectors & Monitors ====================
            list.Add(MakeNecExtSet("epson-proj-1", "Epson", IrDeviceCategory.Projector, "Code 1 (Epson Home Cinema 0x83/0x55)", "Epson Home Cinema / Pro Cinema Projectors", 0x83, 0x55, 0x90, 0x92, 0x93, 0x94, 0x95));
            list.Add(MakeNecExtSet("benq-proj-1", "BenQ", IrDeviceCategory.Projector, "Code 1 (BenQ Projector 0x00/0xC3)", "BenQ TK / HT / W series Projectors", 0x00, 0xC3, 0x02, 0x82, 0x83, 0x84, 0x0B));
            list.Add(MakeNecExtSet("optoma-proj-1", "Optoma", IrDeviceCategory.Projector, "Code 1 (Optoma NEC 0x4C/0xB3)", "Optoma UHD / GT / HD Projectors", 0x4C, 0xB3, 0x02, 0x81, 0x82, 0x83, 0x16));
            list.Add(MakeNecSet("lg-mon-1", "LG Monitor", IrDeviceCategory.Projector, "Code 1 (LG UltraGear / Smart Monitor)", "LG Smart Monitors & Commercial Displays", 0x04, 0x08, 0x02, 0x03, 0x09, 0x0B));
            list.Add(MakeSamsungTv("samsung-mon-1", "Samsung Monitor", IrDeviceCategory.Projector, "Code 1 (Samsung Smart Monitor M5/M7/M8)", "Samsung Smart Monitors & Odyssey", 0x07, 0x02, 0x07, 0x0B, 0x0F, 0x01));

            return list;
        }

        private static IrCodeSet MakeNecSet(string id, string brand, IrDeviceCategory cat, string name, string desc,
            byte addr, byte pwr, byte volUp, byte volDn, byte mute, byte input)
        {
            IrCodeSet cs = new IrCodeSet(id, brand, cat, name, desc);
            cs.Codes[IrButtonSlot.Power] = IrProtocolEncoder.EncodeNec(addr, pwr);
            cs.Codes[IrButtonSlot.VolumeUp] = IrProtocolEncoder.EncodeNec(addr, volUp);
            cs.Codes[IrButtonSlot.VolumeDown] = IrProtocolEncoder.EncodeNec(addr, volDn);
            cs.Codes[IrButtonSlot.Mute] = IrProtocolEncoder.EncodeNec(addr, mute);
            cs.Codes[IrButtonSlot.Input] = IrProtocolEncoder.EncodeNec(addr, input);
            return cs;
        }

        private static IrCodeSet MakeNecExtSet(string id, string brand, IrDeviceCategory cat, string name, string desc,
            byte addrLo, byte addrHi, byte pwr, byte volUp, byte volDn, byte mute, byte input)
        {
            IrCodeSet cs = new IrCodeSet(id, brand, cat, name, desc);
            cs.Codes[IrButtonSlot.Power] = IrProtocolEncoder.EncodeNecExt(addrLo, addrHi, pwr);
            cs.Codes[IrButtonSlot.VolumeUp] = IrProtocolEncoder.EncodeNecExt(addrLo, addrHi, volUp);
            cs.Codes[IrButtonSlot.VolumeDown] = IrProtocolEncoder.EncodeNecExt(addrLo, addrHi, volDn);
            cs.Codes[IrButtonSlot.Mute] = IrProtocolEncoder.EncodeNecExt(addrLo, addrHi, mute);
            cs.Codes[IrButtonSlot.Input] = IrProtocolEncoder.EncodeNecExt(addrLo, addrHi, input);
            return cs;
        }

        private static IrCodeSet MakeSamsungTv(string id, string brand, IrDeviceCategory cat, string name, string desc,
            byte addr, byte pwr, byte volUp, byte volDn, byte mute, byte input)
        {
            IrCodeSet cs = new IrCodeSet(id, brand, cat, name, desc);
            cs.Codes[IrButtonSlot.Power] = IrProtocolEncoder.EncodeSamsung32(addr, pwr);
            cs.Codes[IrButtonSlot.VolumeUp] = IrProtocolEncoder.EncodeSamsung32(addr, volUp);
            cs.Codes[IrButtonSlot.VolumeDown] = IrProtocolEncoder.EncodeSamsung32(addr, volDn);
            cs.Codes[IrButtonSlot.Mute] = IrProtocolEncoder.EncodeSamsung32(addr, mute);
            cs.Codes[IrButtonSlot.Input] = IrProtocolEncoder.EncodeSamsung32(addr, input);
            return cs;
        }

        private static IrCodeSet MakeSonySircSet(string id, string brand, IrDeviceCategory cat, string name, string desc,
            int bits, int addr, int pwr, int volUp, int volDn, int mute, int input)
        {
            IrCodeSet cs = new IrCodeSet(id, brand, cat, name, desc);
            cs.Codes[IrButtonSlot.Power] = IrProtocolEncoder.EncodeSonySirc(bits, addr, pwr);
            cs.Codes[IrButtonSlot.VolumeUp] = IrProtocolEncoder.EncodeSonySirc(bits, addr, volUp);
            cs.Codes[IrButtonSlot.VolumeDown] = IrProtocolEncoder.EncodeSonySirc(bits, addr, volDn);
            cs.Codes[IrButtonSlot.Mute] = IrProtocolEncoder.EncodeSonySirc(bits, addr, mute);
            cs.Codes[IrButtonSlot.Input] = IrProtocolEncoder.EncodeSonySirc(bits, addr, input);
            return cs;
        }

        private static IrCodeSet MakeRc5Set(string id, string brand, IrDeviceCategory cat, string name, string desc,
            int addr, int pwr, int volUp, int volDn, int mute, int input)
        {
            IrCodeSet cs = new IrCodeSet(id, brand, cat, name, desc);
            cs.Codes[IrButtonSlot.Power] = IrProtocolEncoder.EncodeRc5(addr, pwr);
            cs.Codes[IrButtonSlot.VolumeUp] = IrProtocolEncoder.EncodeRc5(addr, volUp);
            cs.Codes[IrButtonSlot.VolumeDown] = IrProtocolEncoder.EncodeRc5(addr, volDn);
            cs.Codes[IrButtonSlot.Mute] = IrProtocolEncoder.EncodeRc5(addr, mute);
            cs.Codes[IrButtonSlot.Input] = IrProtocolEncoder.EncodeRc5(addr, input);
            return cs;
        }

        private static IrCodeSet MakeRc6Set(string id, string brand, IrDeviceCategory cat, string name, string desc,
            int addr, int pwr, int volUp, int volDn, int mute, int input)
        {
            IrCodeSet cs = new IrCodeSet(id, brand, cat, name, desc);
            cs.Codes[IrButtonSlot.Power] = IrProtocolEncoder.EncodeRc6(addr, pwr);
            cs.Codes[IrButtonSlot.VolumeUp] = IrProtocolEncoder.EncodeRc6(addr, volUp);
            cs.Codes[IrButtonSlot.VolumeDown] = IrProtocolEncoder.EncodeRc6(addr, volDn);
            cs.Codes[IrButtonSlot.Mute] = IrProtocolEncoder.EncodeRc6(addr, mute);
            cs.Codes[IrButtonSlot.Input] = IrProtocolEncoder.EncodeRc6(addr, input);
            return cs;
        }

        private static IrCodeSet MakePanasonicSet(string id, string brand, IrDeviceCategory cat, string name, string desc,
            ushort oem, byte dev, byte sub, byte pwr, byte volUp, byte volDn, byte mute, byte input)
        {
            IrCodeSet cs = new IrCodeSet(id, brand, cat, name, desc);
            cs.Codes[IrButtonSlot.Power] = IrProtocolEncoder.EncodePanasonicKaseikyo(oem, dev, sub, pwr);
            cs.Codes[IrButtonSlot.VolumeUp] = IrProtocolEncoder.EncodePanasonicKaseikyo(oem, dev, sub, volUp);
            cs.Codes[IrButtonSlot.VolumeDown] = IrProtocolEncoder.EncodePanasonicKaseikyo(oem, dev, sub, volDn);
            cs.Codes[IrButtonSlot.Mute] = IrProtocolEncoder.EncodePanasonicKaseikyo(oem, dev, sub, mute);
            cs.Codes[IrButtonSlot.Input] = IrProtocolEncoder.EncodePanasonicKaseikyo(oem, dev, sub, input);
            return cs;
        }

        private static IrCodeSet MakeRcaSet(string id, string brand, IrDeviceCategory cat, string name, string desc,
            byte addr, byte pwr, byte volUp, byte volDn, byte mute, byte input)
        {
            IrCodeSet cs = new IrCodeSet(id, brand, cat, name, desc);
            cs.Codes[IrButtonSlot.Power] = IrProtocolEncoder.EncodeRca(addr, pwr);
            cs.Codes[IrButtonSlot.VolumeUp] = IrProtocolEncoder.EncodeRca(addr, volUp);
            cs.Codes[IrButtonSlot.VolumeDown] = IrProtocolEncoder.EncodeRca(addr, volDn);
            cs.Codes[IrButtonSlot.Mute] = IrProtocolEncoder.EncodeRca(addr, mute);
            cs.Codes[IrButtonSlot.Input] = IrProtocolEncoder.EncodeRca(addr, input);
            return cs;
        }

        private static IrCodeSet MakeJvcSet(string id, string brand, IrDeviceCategory cat, string name, string desc,
            byte addr, byte pwr, byte volUp, byte volDn, byte mute, byte input)
        {
            IrCodeSet cs = new IrCodeSet(id, brand, cat, name, desc);
            cs.Codes[IrButtonSlot.Power] = IrProtocolEncoder.EncodeJvc(addr, pwr);
            cs.Codes[IrButtonSlot.VolumeUp] = IrProtocolEncoder.EncodeJvc(addr, volUp);
            cs.Codes[IrButtonSlot.VolumeDown] = IrProtocolEncoder.EncodeJvc(addr, volDn);
            cs.Codes[IrButtonSlot.Mute] = IrProtocolEncoder.EncodeJvc(addr, mute);
            cs.Codes[IrButtonSlot.Input] = IrProtocolEncoder.EncodeJvc(addr, input);
            return cs;
        }

        private static IrCodeSet MakeSharpSet(string id, string brand, IrDeviceCategory cat, string name, string desc,
            byte addr, byte pwr, byte volUp, byte volDn, byte mute, byte input)
        {
            IrCodeSet cs = new IrCodeSet(id, brand, cat, name, desc);
            cs.Codes[IrButtonSlot.Power] = IrProtocolEncoder.EncodeSharpDenon(addr, pwr, 0x02);
            cs.Codes[IrButtonSlot.VolumeUp] = IrProtocolEncoder.EncodeSharpDenon(addr, volUp, 0x02);
            cs.Codes[IrButtonSlot.VolumeDown] = IrProtocolEncoder.EncodeSharpDenon(addr, volDn, 0x02);
            cs.Codes[IrButtonSlot.Mute] = IrProtocolEncoder.EncodeSharpDenon(addr, mute, 0x02);
            cs.Codes[IrButtonSlot.Input] = IrProtocolEncoder.EncodeSharpDenon(addr, input, 0x02);
            return cs;
        }

        private static IrCodeSet MakeDenonSet(string id, string brand, IrDeviceCategory cat, string name, string desc,
            byte addr, byte pwr, byte volUp, byte volDn, byte mute, byte input)
        {
            IrCodeSet cs = new IrCodeSet(id, brand, cat, name, desc);
            cs.Codes[IrButtonSlot.Power] = IrProtocolEncoder.EncodeSharpDenon(addr, pwr, 0x00);
            cs.Codes[IrButtonSlot.VolumeUp] = IrProtocolEncoder.EncodeSharpDenon(addr, volUp, 0x00);
            cs.Codes[IrButtonSlot.VolumeDown] = IrProtocolEncoder.EncodeSharpDenon(addr, volDn, 0x00);
            cs.Codes[IrButtonSlot.Mute] = IrProtocolEncoder.EncodeSharpDenon(addr, mute, 0x00);
            cs.Codes[IrButtonSlot.Input] = IrProtocolEncoder.EncodeSharpDenon(addr, input, 0x00);
            return cs;
        }
    }
}
