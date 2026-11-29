using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using ChromecastRemoteIR.Protocol;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace ChromecastRemoteIR.Bluetooth
{
    public sealed class BleRemoteInfo
    {
        public string DeviceId { get; set; }
        public string Name { get; set; }
        public string MacAddress { get; set; }
        public bool IsConnected { get; set; }
        public bool HasIrService { get; set; }

        public string DisplayText
        {
            get
            {
                string irBadge = HasIrService ? " [IR Ready]" : "";
                string connBadge = IsConnected ? "Connected" : "Paired";
                return string.Format("{0} ({1}) - {2}{3}", Name, MacAddress, connBadge, irBadge);
            }
        }
    }

    public sealed class RemoteConnectionDetails
    {
        public string DeviceId { get; set; }
        public string Name { get; set; }
        public string MacAddress { get; set; }
        public string Manufacturer { get; set; }
        public string ModelNumber { get; set; }
        public string FirmwareRevision { get; set; }
        public string HardwareRevision { get; set; }
        public int? BatteryPercent { get; set; }
        public int MaxPduSize { get; set; }
        public string WriteMode { get; set; }
        public bool SupportsKeyEventNotify { get; set; }
        public string CharacteristicSummary { get; set; }
    }

    public sealed class ChromecastRemoteBle : IDisposable
    {
        public static readonly Guid IrServiceUuid = new Guid("d343bfc0-5a21-4f05-bc7d-af01f617b664");
        public static readonly Guid IrProgControlUuid = new Guid("d343bfc1-5a21-4f05-bc7d-af01f617b664");
        public static readonly Guid IrKeyIdUuid = new Guid("d343bfc2-5a21-4f05-bc7d-af01f617b664");
        public static readonly Guid IrCodeUuid = new Guid("d343bfc3-5a21-4f05-bc7d-af01f617b664");
        public static readonly Guid IrSuppressUuid = new Guid("d343bfc4-5a21-4f05-bc7d-af01f617b664");
        public static readonly Guid IrKeyEventUuid = new Guid("d343bfc5-5a21-4f05-bc7d-af01f617b664");

        private static readonly Guid DeviceInfoServiceUuid = new Guid("0000180a-0000-1000-8000-00805f9b34fb");
        private static readonly Guid BatteryServiceUuid = new Guid("0000180f-0000-1000-8000-00805f9b34fb");

        private static readonly Guid ModelNumberUuid = new Guid("00002a24-0000-1000-8000-00805f9b34fb");
        private static readonly Guid FirmwareRevUuid = new Guid("00002a26-0000-1000-8000-00805f9b34fb");
        private static readonly Guid HardwareRevUuid = new Guid("00002a27-0000-1000-8000-00805f9b34fb");
        private static readonly Guid ManufacturerUuid = new Guid("00002a29-0000-1000-8000-00805f9b34fb");
        private static readonly Guid BatteryLevelUuid = new Guid("00002a19-0000-1000-8000-00805f9b34fb");

        private BluetoothLEDevice _device;
        private GattSession _session;
        private GattDeviceService _irService;
        private GattCharacteristic _progControlChar;
        private GattCharacteristic _keyIdChar;
        private GattCharacteristic _codeChar;
        private GattCharacteristic _suppressChar;
        private GattCharacteristic _keyEventChar;
        private TypedEventHandler<GattCharacteristic, GattValueChangedEventArgs> _keyEventHandler;

        public Action<string> OnLog { get; set; }
        public Action<IrButtonSlot, bool> OnIrKeyEvent { get; set; }
        public bool HardwareReadbackSupported { get; private set; }
        public RemoteConnectionDetails CurrentDetails { get; private set; }

        public bool IsConnected
        {
            get { return _device != null && _irService != null && _progControlChar != null && _keyIdChar != null && _codeChar != null; }
        }

        private void Log(string msg)
        {
            Action<string> handler = OnLog;
            if (handler != null)
            {
                handler(msg);
            }
        }

        public static string FormatMac(ulong address)
        {
            byte[] b = BitConverter.GetBytes(address);
            return string.Format("{0:X2}:{1:X2}:{2:X2}:{3:X2}:{4:X2}:{5:X2}", b[5], b[4], b[3], b[2], b[1], b[0]);
        }

        private static Task<T> Await<T>(IAsyncOperation<T> op)
        {
            TaskCompletionSource<T> tcs = new TaskCompletionSource<T>();
            op.Completed = delegate(IAsyncOperation<T> asyncInfo, AsyncStatus status)
            {
                if (status == AsyncStatus.Completed)
                {
                    try { tcs.TrySetResult(asyncInfo.GetResults()); }
                    catch (Exception ex) { tcs.TrySetException(ex); }
                }
                else if (status == AsyncStatus.Canceled)
                {
                    tcs.TrySetCanceled();
                }
                else
                {
                    Exception err = asyncInfo.ErrorCode;
                    tcs.TrySetException(err ?? new InvalidOperationException("WinRT async operation failed: " + status));
                }
            };
            return tcs.Task;
        }

        private static byte[] BufferToBytes(IBuffer buf)
        {
            if (buf == null || buf.Length == 0) return new byte[0];
            byte[] data = new byte[buf.Length];
            using (DataReader reader = DataReader.FromBuffer(buf))
            {
                reader.ReadBytes(data);
            }
            return data;
        }

        private static IBuffer BytesToBuffer(byte[] data)
        {
            using (DataWriter writer = new DataWriter())
            {
                if (data != null && data.Length > 0)
                {
                    writer.WriteBytes(data);
                }
                return writer.DetachBuffer();
            }
        }

        public async Task<List<BleRemoteInfo>> DiscoverPairedRemotesAsync()
        {
            Log("Scanning Windows paired Bluetooth LE devices...");
            string[] extraProps = new string[] { "System.Devices.ContainerId" };
            string bleSelector = BluetoothLEDevice.GetDeviceSelectorFromPairingState(true);
            DeviceInformationCollection devices = await Await(DeviceInformation.FindAllAsync(bleSelector, extraProps)).ConfigureAwait(false);

            HashSet<string> irCapableContainerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string irSvcSelector = GattDeviceService.GetDeviceSelectorFromUuid(IrServiceUuid);
                DeviceInformationCollection irServices = await Await(DeviceInformation.FindAllAsync(irSvcSelector, extraProps)).ConfigureAwait(false);
                for (int i = 0; i < irServices.Count; i++)
                {
                    object cidObj;
                    if (irServices[i].Properties.TryGetValue("System.Devices.ContainerId", out cidObj) && cidObj != null)
                    {
                        irCapableContainerIds.Add(cidObj.ToString());
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Note: GATT IR service selector query returned: " + ex.Message);
            }

            List<BleRemoteInfo> results = new List<BleRemoteInfo>();
            for (int i = 0; i < devices.Count; i++)
            {
                DeviceInformation di = devices[i];
                bool hasIr = false;
                object cidObj;
                if (di.Properties.TryGetValue("System.Devices.ContainerId", out cidObj) && cidObj != null)
                {
                    hasIr = irCapableContainerIds.Contains(cidObj.ToString());
                }

                bool isConnected = false;
                string mac = ExtractMacFromDeviceId(di.Id);
                try
                {
                    using (BluetoothLEDevice dev = await Await(BluetoothLEDevice.FromIdAsync(di.Id)).ConfigureAwait(false))
                    {
                        if (dev != null)
                        {
                            isConnected = dev.ConnectionStatus == BluetoothConnectionStatus.Connected;
                            mac = FormatMac(dev.BluetoothAddress);
                            if (!hasIr)
                            {
                                GattDeviceServicesResult cachedIr = await Await(dev.GetGattServicesForUuidAsync(IrServiceUuid, BluetoothCacheMode.Cached)).ConfigureAwait(false);
                                if (cachedIr.Status == GattCommunicationStatus.Success && cachedIr.Services.Count > 0)
                                {
                                    hasIr = true;
                                    for (int s = 0; s < cachedIr.Services.Count; s++)
                                    {
                                        cachedIr.Services[s].Dispose();
                                    }
                                }
                            }
                        }
                    }
                }
                catch
                {
                }

                BleRemoteInfo info = new BleRemoteInfo();
                info.DeviceId = di.Id;
                info.Name = string.IsNullOrEmpty(di.Name) ? "Unknown BLE Device" : di.Name;
                info.MacAddress = mac;
                info.IsConnected = isConnected;
                info.HasIrService = hasIr;
                results.Add(info);
            }

            results.Sort(delegate(BleRemoteInfo a, BleRemoteInfo b)
            {
                int irCmp = b.HasIrService.CompareTo(a.HasIrService);
                if (irCmp != 0) return irCmp;
                int connCmp = b.IsConnected.CompareTo(a.IsConnected);
                if (connCmp != 0) return connCmp;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            Log(string.Format("Found {0} paired BLE device(s).", results.Count));
            return results;
        }

        private static string ExtractMacFromDeviceId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Unknown";
            int dash = id.LastIndexOf('-');
            if (dash >= 0 && dash + 1 < id.Length)
            {
                return id.Substring(dash + 1).ToUpperInvariant();
            }
            return "Unknown";
        }

        public async Task<RemoteConnectionDetails> ConnectAsync(string deviceId)
        {
            Disconnect();

            Log("Connecting to BLE device...");
            _device = await Await(BluetoothLEDevice.FromIdAsync(deviceId)).ConfigureAwait(false);
            if (_device == null)
            {
                throw new InvalidOperationException("Failed to open paired Bluetooth LE device.");
            }

            string mac = FormatMac(_device.BluetoothAddress);
            Log(string.Format("Opened '{0}' ({1}), status: {2}", _device.Name, mac, _device.ConnectionStatus));

            int maxPdu = 23;
            try
            {
                _session = await Await(GattSession.FromDeviceIdAsync(_device.BluetoothDeviceId)).ConfigureAwait(false);
                if (_session != null)
                {
                    maxPdu = _session.MaxPduSize;
                    Log(string.Format("GATT session MaxPduSize = {0} bytes (max payload {1} bytes).", maxPdu, Math.Max(20, maxPdu - 3)));
                }
            }
            catch (Exception ex)
            {
                Log("Warning: Could not query GattSession MaxPduSize: " + ex.Message);
            }

            GattDeviceServicesResult svcResult = await Await(_device.GetGattServicesForUuidAsync(IrServiceUuid, BluetoothCacheMode.Uncached)).ConfigureAwait(false);
            if (svcResult.Status != GattCommunicationStatus.Success || svcResult.Services.Count == 0)
            {
                Log("Uncached IR service query failed (" + svcResult.Status + "); retrying with Cached mode...");
                svcResult = await Await(_device.GetGattServicesForUuidAsync(IrServiceUuid, BluetoothCacheMode.Cached)).ConfigureAwait(false);
            }

            if (svcResult.Status != GattCommunicationStatus.Success || svcResult.Services.Count == 0)
            {
                Disconnect();
                throw new InvalidOperationException(
                    string.Format("Google IR-over-BLE service ({0}) not found on '{1}' (status: {2}). Wake the remote by pressing a button and retry.",
                    IrServiceUuid, mac, svcResult.Status));
            }

            _irService = svcResult.Services[0];
            GattCharacteristicsResult charRes = await Await(_irService.GetCharacteristicsAsync(BluetoothCacheMode.Uncached)).ConfigureAwait(false);
            if (charRes.Status != GattCommunicationStatus.Success || charRes.Characteristics.Count == 0)
            {
                charRes = await Await(_irService.GetCharacteristicsAsync(BluetoothCacheMode.Cached)).ConfigureAwait(false);
            }

            if (charRes.Status != GattCommunicationStatus.Success)
            {
                Disconnect();
                throw new InvalidOperationException("Failed to enumerate IR GATT characteristics: " + charRes.Status);
            }

            StringBuilder charLog = new StringBuilder();
            for (int i = 0; i < charRes.Characteristics.Count; i++)
            {
                GattCharacteristic ch = charRes.Characteristics[i];
                if (ch.Uuid == IrProgControlUuid) _progControlChar = ch;
                else if (ch.Uuid == IrKeyIdUuid) _keyIdChar = ch;
                else if (ch.Uuid == IrCodeUuid) _codeChar = ch;
                else if (ch.Uuid == IrSuppressUuid) _suppressChar = ch;
                else if (ch.Uuid == IrKeyEventUuid) _keyEventChar = ch;

                string descLine = string.Format("  {0} (0x{1:X4}): {2}", ch.Uuid, ch.AttributeHandle, ch.CharacteristicProperties);
                Log(descLine);
                if (charLog.Length > 0) charLog.AppendLine();
                charLog.Append(descLine.Trim());
            }

            if (_progControlChar == null || _keyIdChar == null || _codeChar == null)
            {
                Disconnect();
                throw new InvalidOperationException("Remote is missing required IR characteristics (BFC1/BFC2/BFC3).");
            }

            bool usesWriteWithResp = (_codeChar.CharacteristicProperties & GattCharacteristicProperties.Write) != 0;
            bool supportsNotify = _keyEventChar != null && (_keyEventChar.CharacteristicProperties & GattCharacteristicProperties.Notify) != 0;
            HardwareReadbackSupported =
                ((_progControlChar.CharacteristicProperties & GattCharacteristicProperties.Read) != 0) ||
                ((_keyIdChar.CharacteristicProperties & GattCharacteristicProperties.Read) != 0) ||
                ((_codeChar.CharacteristicProperties & GattCharacteristicProperties.Read) != 0) ||
                (_suppressChar != null && (_suppressChar.CharacteristicProperties & GattCharacteristicProperties.Read) != 0);

            if (!HardwareReadbackSupported)
            {
                Log("Remote IR characteristics (BFC1-BFC4) are write-only; hardware flash cannot be read back over BLE.");
            }

            RemoteConnectionDetails details = new RemoteConnectionDetails();
            details.DeviceId = deviceId;
            details.Name = _device.Name;
            details.MacAddress = mac;
            details.MaxPduSize = maxPdu;
            details.WriteMode = usesWriteWithResp ? "WriteWithResponse" : "WriteWithoutResponse";
            details.SupportsKeyEventNotify = supportsNotify;
            details.CharacteristicSummary = charLog.ToString();

            await ReadDeviceInfoAsync(details).ConfigureAwait(false);
            CurrentDetails = details;
            return details;
        }

        private async Task ReadDeviceInfoAsync(RemoteConnectionDetails details)
        {
            try
            {
                GattDeviceServicesResult disRes = await Await(_device.GetGattServicesForUuidAsync(DeviceInfoServiceUuid, BluetoothCacheMode.Cached)).ConfigureAwait(false);
                if (disRes.Status == GattCommunicationStatus.Success && disRes.Services.Count > 0)
                {
                    using (GattDeviceService dis = disRes.Services[0])
                    {
                        GattCharacteristicsResult chars = await Await(dis.GetCharacteristicsAsync(BluetoothCacheMode.Cached)).ConfigureAwait(false);
                        if (chars.Status == GattCommunicationStatus.Success)
                        {
                            for (int i = 0; i < chars.Characteristics.Count; i++)
                            {
                                GattCharacteristic ch = chars.Characteristics[i];
                                if (ch.Uuid == ManufacturerUuid) details.Manufacturer = await ReadStringCharAsync(ch).ConfigureAwait(false);
                                else if (ch.Uuid == ModelNumberUuid) details.ModelNumber = await ReadStringCharAsync(ch).ConfigureAwait(false);
                                else if (ch.Uuid == FirmwareRevUuid) details.FirmwareRevision = await ReadStringCharAsync(ch).ConfigureAwait(false);
                                else if (ch.Uuid == HardwareRevUuid) details.HardwareRevision = await ReadStringCharAsync(ch).ConfigureAwait(false);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Note: Could not read Device Information Service: " + ex.Message);
            }

            try
            {
                GattDeviceServicesResult batRes = await Await(_device.GetGattServicesForUuidAsync(BatteryServiceUuid, BluetoothCacheMode.Uncached)).ConfigureAwait(false);
                if (batRes.Status == GattCommunicationStatus.Success && batRes.Services.Count > 0)
                {
                    using (GattDeviceService bat = batRes.Services[0])
                    {
                        GattCharacteristicsResult chars = await Await(bat.GetCharacteristicsAsync(BluetoothCacheMode.Cached)).ConfigureAwait(false);
                        for (int i = 0; i < chars.Characteristics.Count; i++)
                        {
                            if (chars.Characteristics[i].Uuid == BatteryLevelUuid)
                            {
                                GattReadResult read = await Await(chars.Characteristics[i].ReadValueAsync(BluetoothCacheMode.Uncached)).ConfigureAwait(false);
                                if (read.Status == GattCommunicationStatus.Success && read.Value != null && read.Value.Length > 0)
                                {
                                    byte[] data = BufferToBytes(read.Value);
                                    details.BatteryPercent = data[0];
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Note: Could not read Battery level: " + ex.Message);
            }
        }

        private static async Task<string> ReadStringCharAsync(GattCharacteristic ch)
        {
            GattReadResult read = await Await(ch.ReadValueAsync(BluetoothCacheMode.Cached)).ConfigureAwait(false);
            if (read.Status != GattCommunicationStatus.Success || read.Value == null || read.Value.Length == 0)
            {
                return null;
            }
            byte[] data = BufferToBytes(read.Value);
            return Encoding.UTF8.GetString(data).TrimEnd('\0').Trim();
        }

        private async Task WriteCharacteristicAsync(GattCharacteristic ch, byte[] data, string label)
        {
            GattWriteOption option = (ch.CharacteristicProperties & GattCharacteristicProperties.Write) != 0
                ? GattWriteOption.WriteWithResponse
                : GattWriteOption.WriteWithoutResponse;

            IBuffer buffer = BytesToBuffer(data);
            GattCommunicationStatus status = await Await(ch.WriteValueAsync(buffer, option)).ConfigureAwait(false);
            if (status != GattCommunicationStatus.Success)
            {
                throw new InvalidOperationException(string.Format("GATT write failed on {0} ({1}): {2}", label, option, status));
            }
        }

        public async Task ProgramButtonsAsync(IEnumerable<IrButtonConfig> buttons, IProgress<string> progress)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Not connected to a remote with IR GATT service.");
            }

            List<IrButtonConfig> active = new List<IrButtonConfig>();
            foreach (IrButtonConfig cfg in buttons)
            {
                if (cfg != null && cfg.IsConfigured)
                {
                    cfg.Payload.ToBytes(); // validate <= 300 bytes
                    active.Add(cfg);
                }
            }

            active.Sort(delegate(IrButtonConfig a, IrButtonConfig b)
            {
                return ((ushort)a.Slot).CompareTo((ushort)b.Slot);
            });

            int maxChunk = CurrentDetails != null ? Math.Max(20, CurrentDetails.MaxPduSize - 3) : 20;

            ReportProgress(progress, "Starting IR programming session (writing 0x01 to BFC1)...");
            await WriteCharacteristicAsync(_progControlChar, new byte[] { 0x01 }, "IR_PROG_CONTROL").ConfigureAwait(false);
            await Task.Delay(60).ConfigureAwait(false);

            for (int i = 0; i < active.Count; i++)
            {
                IrButtonConfig btn = active[i];
                byte[] keyIdBytes = IrButtonConfig.GetKeyIdBytes(btn.Slot);
                byte[] irBytes = btn.Payload.ToBytes();

                int offset = 0;
                int chunkIndex = 0;
                while (offset < irBytes.Length)
                {
                    int len = Math.Min(maxChunk, irBytes.Length - offset);
                    byte[] chunk = new byte[len];
                    System.Buffer.BlockCopy(irBytes, offset, chunk, 0, len);

                    ReportProgress(progress, string.Format(
                        "Programming {0} (0x{1:X4}) chunk {2} ({3} bytes)...",
                        IrButtonConfig.GetSlotDisplayName(btn.Slot), (ushort)btn.Slot, chunkIndex + 1, len));

                    // app_ir.c resets current_programming_key_id to INVALID_KEY_ID after each IR_CODE write,
                    // so always write IR_KEY_ID before each IR_CODE chunk.
                    await WriteCharacteristicAsync(_keyIdChar, keyIdBytes, "IR_KEY_ID").ConfigureAwait(false);
                    await Task.Delay(35).ConfigureAwait(false);

                    await WriteCharacteristicAsync(_codeChar, chunk, "IR_CODE").ConfigureAwait(false);
                    await Task.Delay(45).ConfigureAwait(false);

                    offset += len;
                    chunkIndex++;
                }
            }

            ReportProgress(progress, "Committing IR table to remote flash (writing 0x00 to BFC1)...");
            await Task.Delay(40).ConfigureAwait(false);
            await WriteCharacteristicAsync(_progControlChar, new byte[] { 0x00 }, "IR_PROG_CONTROL").ConfigureAwait(false);
            await Task.Delay(80).ConfigureAwait(false);

            ReportProgress(progress, string.Format("Success: programmed {0} IR button(s) to remote flash.", active.Count));
        }

        public async Task ResetToBluetoothOnlyAsync(IProgress<string> progress)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Not connected to a remote with IR GATT service.");
            }

            ReportProgress(progress, "Clearing IR flash table (BFC1 = 0x01 then 0x00)...");
            await WriteCharacteristicAsync(_progControlChar, new byte[] { 0x01 }, "IR_PROG_CONTROL").ConfigureAwait(false);
            await Task.Delay(80).ConfigureAwait(false);
            await WriteCharacteristicAsync(_progControlChar, new byte[] { 0x00 }, "IR_PROG_CONTROL").ConfigureAwait(false);
            await Task.Delay(80).ConfigureAwait(false);
            ReportProgress(progress, "All programmable buttons restored to Bluetooth HID mode.");
        }

        public async Task SetSuppressedKeysAsync(IEnumerable<IrButtonSlot> suppressedKeys)
        {
            if (_suppressChar == null)
            {
                throw new InvalidOperationException("IR_SUPPRESS characteristic (BFC4) is not available on this remote.");
            }

            List<byte> payload = new List<byte>();
            if (suppressedKeys != null)
            {
                foreach (IrButtonSlot slot in suppressedKeys)
                {
                    byte[] keyBytes = IrButtonConfig.GetKeyIdBytes(slot);
                    payload.Add(keyBytes[0]);
                    payload.Add(keyBytes[1]);
                }
            }

            await WriteCharacteristicAsync(_suppressChar, payload.ToArray(), "IR_SUPPRESS").ConfigureAwait(false);
            Log(payload.Count == 0
                ? "Cleared IR suppress list (all programmed buttons emit IR)."
                : string.Format("Updated IR suppress list ({0} key(s) switched to temporary BLE HID mode).", payload.Count / 2));
        }

        public async Task<bool> TryStartIrKeyEventMonitorAsync()
        {
            if (_keyEventChar == null)
            {
                return false;
            }
            if ((_keyEventChar.CharacteristicProperties & GattCharacteristicProperties.Notify) == 0)
            {
                Log("IR_KEY_EVENT (BFC5) does not expose Notify on this firmware; live IR key detection is unavailable.");
                return false;
            }

            try
            {
                if (_keyEventHandler == null)
                {
                    _keyEventHandler = new TypedEventHandler<GattCharacteristic, GattValueChangedEventArgs>(OnKeyEventValueChanged);
                }
                _keyEventChar.ValueChanged -= _keyEventHandler;
                _keyEventChar.ValueChanged += _keyEventHandler;

                GattCommunicationStatus cccdStatus = await Await(
                    _keyEventChar.WriteClientCharacteristicConfigurationDescriptorAsync(
                        GattClientCharacteristicConfigurationDescriptorValue.Notify)).ConfigureAwait(false);
                if (cccdStatus == GattCommunicationStatus.Success)
                {
                    Log("Subscribed to IR_KEY_EVENT (BFC5) notifications.");
                    return true;
                }
                Log("Could not subscribe to IR_KEY_EVENT (BFC5): " + cccdStatus);
                return false;
            }
            catch (Exception ex)
            {
                Log("Note: IR_KEY_EVENT (BFC5) notify setup skipped: " + ex.Message);
                return false;
            }
        }

        private void OnKeyEventValueChanged(GattCharacteristic sender, GattValueChangedEventArgs args)
        {
            try
            {
                byte[] data = BufferToBytes(args.CharacteristicValue);
                if (data.Length >= 3)
                {
                    bool isDown = data[0] == 0;
                    ushort keyCode = (ushort)((data[1] << 8) | data[2]);
                    IrButtonSlot slot = (IrButtonSlot)keyCode;
                    Log(string.Format("IR_KEY_EVENT: {0} (0x{1:X4}) {2}",
                        IrButtonConfig.GetSlotDisplayName(slot), keyCode, isDown ? "DOWN" : "UP"));

                    Action<IrButtonSlot, bool> handler = OnIrKeyEvent;
                    if (handler != null)
                    {
                        handler(slot, isDown);
                    }
                }
            }
            catch
            {
            }
        }

        private void ReportProgress(IProgress<string> progress, string msg)
        {
            Log(msg);
            if (progress != null)
            {
                progress.Report(msg);
            }
        }

        public void Disconnect()
        {
            if (_keyEventChar != null && _keyEventHandler != null)
            {
                try { _keyEventChar.ValueChanged -= _keyEventHandler; }
                catch { }
            }
            if (_irService != null)
            {
                _irService.Dispose();
                _irService = null;
            }
            if (_session != null)
            {
                _session.Dispose();
                _session = null;
            }
            if (_device != null)
            {
                _device.Dispose();
                _device = null;
            }
            _progControlChar = null;
            _keyIdChar = null;
            _codeChar = null;
            _suppressChar = null;
            _keyEventChar = null;
            HardwareReadbackSupported = false;
            CurrentDetails = null;
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
