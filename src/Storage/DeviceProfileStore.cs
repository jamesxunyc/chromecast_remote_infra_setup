using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using ChromecastRemoteIR.Protocol;

namespace ChromecastRemoteIR.Storage
{
    public sealed class StoredDeviceProfile
    {
        public string MacAddress { get; set; }
        public string DeviceName { get; set; }
        public string ModelNumber { get; set; }
        public string SavedAtUtc { get; set; }
        public bool UseMagicKeyForFifthButton { get; set; }
        public bool IsResetToBleOnly { get; set; }
        public List<RemoteProfileButtonDto> Buttons { get; set; }

        public StoredDeviceProfile()
        {
            Buttons = new List<RemoteProfileButtonDto>();
        }
    }

    public sealed class DeviceProfileStore
    {
        private readonly string _directoryPath;

        public DeviceProfileStore()
            : this(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ChromecastRemoteIR",
                "devices"))
        {
        }

        public DeviceProfileStore(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                throw new ArgumentException("Directory path cannot be empty.", "directoryPath");
            }
            _directoryPath = directoryPath;
        }

        public string DirectoryPath
        {
            get { return _directoryPath; }
        }

        public static string NormalizeMac(string mac)
        {
            if (string.IsNullOrWhiteSpace(mac))
            {
                return "";
            }
            StringBuilder sb = new StringBuilder(12);
            for (int i = 0; i < mac.Length; i++)
            {
                char c = mac[i];
                if ((c >= '0' && c <= '9') ||
                    (c >= 'a' && c <= 'f') ||
                    (c >= 'A' && c <= 'F'))
                {
                    sb.Append(char.ToUpperInvariant(c));
                }
            }
            return sb.ToString();
        }

        public string GetProfilePath(string mac)
        {
            string norm = NormalizeMac(mac);
            if (norm.Length == 0)
            {
                throw new ArgumentException("Invalid MAC address.", "mac");
            }
            return Path.Combine(_directoryPath, norm + ".json");
        }

        public StoredDeviceProfile Load(string mac)
        {
            string norm = NormalizeMac(mac);
            if (norm.Length == 0)
            {
                return null;
            }

            string path = Path.Combine(_directoryPath, norm + ".json");
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                StoredDeviceProfile profile = ser.Deserialize<StoredDeviceProfile>(json);
                if (profile != null && profile.Buttons == null)
                {
                    profile.Buttons = new List<RemoteProfileButtonDto>();
                }
                return profile;
            }
            catch
            {
                return null;
            }
        }

        public void Save(StoredDeviceProfile profile)
        {
            if (profile == null)
            {
                throw new ArgumentNullException("profile");
            }

            string path = GetProfilePath(profile.MacAddress);
            if (!Directory.Exists(_directoryPath))
            {
                Directory.CreateDirectory(_directoryPath);
            }

            if (profile.Buttons == null)
            {
                profile.Buttons = new List<RemoteProfileButtonDto>();
            }
            if (string.IsNullOrEmpty(profile.SavedAtUtc))
            {
                profile.SavedAtUtc = DateTime.UtcNow.ToString("o");
            }

            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(profile);
            string tmpPath = path + ".tmp";
            File.WriteAllText(tmpPath, json, Encoding.UTF8);
            if (File.Exists(path))
            {
                File.Copy(tmpPath, path, true);
                File.Delete(tmpPath);
            }
            else
            {
                File.Move(tmpPath, path);
            }
        }

        public void Delete(string mac)
        {
            string norm = NormalizeMac(mac);
            if (norm.Length == 0)
            {
                return;
            }

            string path = Path.Combine(_directoryPath, norm + ".json");
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
