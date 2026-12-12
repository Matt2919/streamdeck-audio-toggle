// Windows Core Audio interop: list output devices, read/set the default output,
// and ask a disconnected Bluetooth audio device to reconnect.
// Written for the C# 5 compiler that ships with Windows (csc.exe in .NET Framework 4.x).
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace AudioToggle
{
    [StructLayout(LayoutKind.Sequential)]
    public struct PropertyKey
    {
        public Guid fmtid;
        public int pid;
        public PropertyKey(string g, int p) { fmtid = new Guid(g); pid = p; }
    }

    // PROPVARIANT is 16 bytes on x86 and 24 on x64. 24 is safe for both.
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    public struct PropVariant
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public IntPtr ptr;
        [FieldOffset(8)] public uint uintVal;
    }

    public enum EDataFlow { Render = 0, Capture = 1, All = 2 }
    public enum ERole { Console = 0, Multimedia = 1, Communications = 2 }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(EDataFlow flow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(EDataFlow flow, ERole role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient client);
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorCom { }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
        [PreserveSig] int Commit();
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMNotificationClient
    {
        [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int newState);
        [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDefaultDeviceChanged(EDataFlow flow, ERole role, [MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey key);
    }

    // Undocumented but stable since Windows 7: the interface the Sound control panel uses.
    // Only the vtable order matters, so the unused methods carry no parameters.
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat();
        [PreserveSig] int GetDeviceFormat();
        [PreserveSig] int ResetDeviceFormat();
        [PreserveSig] int SetDeviceFormat();
        [PreserveSig] int GetProcessingPeriod();
        [PreserveSig] int SetProcessingPeriod();
        [PreserveSig] int GetShareMode();
        [PreserveSig] int SetShareMode();
        [PreserveSig] int GetPropertyValue();
        [PreserveSig] int SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, ERole role);
    }

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    class PolicyConfigClient { }

    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceTopology
    {
        [PreserveSig] int GetConnectorCount(out int count);
        [PreserveSig] int GetConnector(int index, out IConnector connector);
    }

    [ComImport, Guid("9c2c4058-23f5-41de-877a-df3af236a09e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IConnector
    {
        [PreserveSig] int GetConnectorType(out int type);
        [PreserveSig] int GetDataFlow(out int flow);
        [PreserveSig] int ConnectTo(IConnector other);
        [PreserveSig] int Disconnect();
        [PreserveSig] int IsConnected([MarshalAs(UnmanagedType.Bool)] out bool connected);
        [PreserveSig] int GetConnectedTo(out IConnector other);
        [PreserveSig] int GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct KsProperty
    {
        public Guid Set;
        public int Id;
        public int Flags;
    }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IKsControl
    {
        [PreserveSig] int KsProperty(ref KsProperty property, int propertyLength, IntPtr data, int dataLength, out int bytesReturned);
    }

    public class AudioDevice
    {
        public string Id;
        public string Name;        // "Headphones (WH-1000XM4)"
        public string DeviceName;  // "WH-1000XM4"
        public string Kind;        // "Headphones", "Speakers", ...
        public int State;          // 1 active, 2 disabled, 4 not present, 8 unplugged
        public int FormFactor;     // 1 speakers, 3 headphones, 5 headset, ...
        public bool Bluetooth;
        public bool HandsFree;     // Bluetooth hands-free (HFP) endpoint: low-quality mono audio
        public bool IsActive { get { return State == AudioManager.StateActive; } }
    }

    public static class AudioManager
    {
        public const int StateActive = 1, StateDisabled = 2, StateNotPresent = 4, StateUnplugged = 8;

        static readonly PropertyKey PkeyFriendlyName = new PropertyKey("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
        static readonly PropertyKey PkeyDeviceDesc = new PropertyKey("a45c254e-df1c-4efd-8020-67d146a850e0", 2);
        static readonly PropertyKey PkeyEnumeratorName = new PropertyKey("a45c254e-df1c-4efd-8020-67d146a850e0", 24);
        static readonly PropertyKey PkeyInterfaceName = new PropertyKey("026e516e-b814-414b-83cd-856d6fef4822", 2);
        static readonly PropertyKey PkeyFormFactor = new PropertyKey("1da5d803-d492-4edd-8c23-e0c0ffee7f0e", 0);
        // Instance ID of the device that owns the endpoint, e.g. "{1}.BTHENUM\{0000110B-...}..." for Bluetooth.
        static readonly PropertyKey PkeyEndpointParent = new PropertyKey("b3f8fa53-0004-438e-9003-51a46e139bfc", 2);

        static readonly Guid KsPropSetBtAudio = new Guid("7fa06c40-b8f6-4c7e-8556-e8c33a12e54d");
        const int KsPropertyOneshotReconnect = 0;
        const int KsPropertyTypeGet = 1;
        const int ClsCtxAll = 23;

        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PropVariant pvar);

        static readonly object Gate = new object();
        static IMMDeviceEnumerator enumerator;

        static IMMDeviceEnumerator Enumerator
        {
            get
            {
                if (enumerator == null) enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                return enumerator;
            }
        }

        // Output devices that are active, unplugged or disabled. Bluetooth headphones that are
        // paired but switched off show up as "unplugged" (or "not present" on some drivers);
        // "not present" devices are only kept if they are Bluetooth, to skip old leftovers.
        public static List<AudioDevice> GetOutputDevices()
        {
            lock (Gate)
            {
                var list = new List<AudioDevice>();
                IMMDeviceCollection coll;
                Check(Enumerator.EnumAudioEndpoints(EDataFlow.Render, 0xF, out coll));
                int count;
                Check(coll.GetCount(out count));
                for (int i = 0; i < count; i++)
                {
                    IMMDevice dev;
                    if (coll.Item(i, out dev) != 0) continue;
                    var d = Describe(dev);
                    Marshal.ReleaseComObject(dev);
                    if (d == null) continue;
                    if (d.State == StateNotPresent && !d.Bluetooth) continue;
                    list.Add(d);
                }
                Marshal.ReleaseComObject(coll);
                list.Sort(delegate (AudioDevice a, AudioDevice b)
                {
                    if (a.IsActive != b.IsActive) return a.IsActive ? -1 : 1;
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
                return list;
            }
        }

        public static string GetDefaultOutputId()
        {
            lock (Gate)
            {
                IMMDevice dev;
                if (Enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out dev) != 0 || dev == null)
                    return null;
                string id;
                dev.GetId(out id);
                Marshal.ReleaseComObject(dev);
                return id;
            }
        }

        public static AudioDevice GetDevice(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (Gate)
            {
                IMMDevice dev;
                if (Enumerator.GetDevice(id, out dev) != 0 || dev == null) return null;
                var d = Describe(dev);
                Marshal.ReleaseComObject(dev);
                return d;
            }
        }

        public static void SetDefaultOutput(string id, bool includeCommunications)
        {
            lock (Gate)
            {
                var policy = (IPolicyConfig)new PolicyConfigClient();
                try
                {
                    Check(policy.SetDefaultEndpoint(id, ERole.Console));
                    Check(policy.SetDefaultEndpoint(id, ERole.Multimedia));
                    if (includeCommunications) Check(policy.SetDefaultEndpoint(id, ERole.Communications));
                }
                finally { Marshal.ReleaseComObject(policy); }
            }
        }

        // Asks Windows to reconnect a paired Bluetooth audio device: the same request the
        // "Connect" button in Settings > Bluetooth sends. Returns false if the request could
        // not be sent; true only means it was sent, not that the device is now connected.
        public static bool RequestBluetoothReconnect(string endpointId, out string error)
        {
            return BluetoothReconnect(endpointId, false, out error);
        }

        // Same path as RequestBluetoothReconnect, but stops before sending the request.
        public static bool CanRequestBluetoothReconnect(string endpointId, out string error)
        {
            return BluetoothReconnect(endpointId, true, out error);
        }

        static bool BluetoothReconnect(string endpointId, bool dryRun, out string error)
        {
            error = null;
            lock (Gate)
            {
                IMMDevice endpoint = null, filter = null;
                object topoObj = null, ksObj = null;
                IConnector connector = null;
                try
                {
                    if (Enumerator.GetDevice(endpointId, out endpoint) != 0) { error = "device not found"; return false; }
                    Guid topoIid = typeof(IDeviceTopology).GUID;
                    int hr = endpoint.Activate(ref topoIid, ClsCtxAll, IntPtr.Zero, out topoObj);
                    if (hr != 0) { error = "topology unavailable (0x" + hr.ToString("X8") + ")"; return false; }
                    var topo = (IDeviceTopology)topoObj;
                    hr = topo.GetConnector(0, out connector);
                    if (hr != 0) { error = "no connector (0x" + hr.ToString("X8") + ")"; return false; }
                    string filterId;
                    hr = connector.GetDeviceIdConnectedTo(out filterId);
                    if (hr != 0) { error = "no driver link (0x" + hr.ToString("X8") + ")"; return false; }
                    hr = Enumerator.GetDevice(filterId, out filter);
                    if (hr != 0) { error = "driver not found (0x" + hr.ToString("X8") + ")"; return false; }
                    Guid ksIid = typeof(IKsControl).GUID;
                    hr = filter.Activate(ref ksIid, ClsCtxAll, IntPtr.Zero, out ksObj);
                    if (hr != 0) { error = "driver control unavailable (0x" + hr.ToString("X8") + ")"; return false; }
                    if (dryRun) return true;
                    var prop = new KsProperty { Set = KsPropSetBtAudio, Id = KsPropertyOneshotReconnect, Flags = KsPropertyTypeGet };
                    int returned;
                    hr = ((IKsControl)ksObj).KsProperty(ref prop, Marshal.SizeOf(typeof(KsProperty)), IntPtr.Zero, 0, out returned);
                    if (hr != 0) { error = "reconnect refused (0x" + hr.ToString("X8") + ")"; return false; }
                    return true;
                }
                catch (Exception ex) { error = ex.Message; return false; }
                finally
                {
                    Release(ksObj); Release(filter); Release(connector); Release(topoObj); Release(endpoint);
                }
            }
        }

        // Waits until the endpoint becomes active or the timeout passes.
        public static bool WaitUntilActive(string id, int timeoutMs)
        {
            var end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < end)
            {
                var d = GetDevice(id);
                if (d != null && d.IsActive) return true;
                Thread.Sleep(250);
            }
            return false;
        }

        public static void RegisterNotifications(IMMNotificationClient client)
        {
            lock (Gate) { Enumerator.RegisterEndpointNotificationCallback(client); }
        }

        // Prints every property of every output endpoint. Used to diagnose odd drivers.
        public static void Dump(System.IO.TextWriter w)
        {
            IMMDeviceCollection coll;
            Check(Enumerator.EnumAudioEndpoints(EDataFlow.Render, 0xF, out coll));
            int count;
            coll.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                IMMDevice dev;
                coll.Item(i, out dev);
                string id; int state;
                dev.GetId(out id); dev.GetState(out state);
                w.WriteLine("=== " + id + "  state=" + state);
                IPropertyStore store;
                if (dev.OpenPropertyStore(0, out store) != 0) continue;
                int n; store.GetCount(out n);
                for (int k = 0; k < n; k++)
                {
                    PropertyKey key; store.GetAt(k, out key);
                    string v = ReadProp(store, key);
                    if (v != null) w.WriteLine("  {" + key.fmtid + "}," + key.pid + " = " + v);
                }
            }
        }

        static AudioDevice Describe(IMMDevice dev)
        {
            var d = new AudioDevice();
            if (dev.GetId(out d.Id) != 0) return null;
            dev.GetState(out d.State);
            IPropertyStore store;
            if (dev.OpenPropertyStore(0, out store) != 0) return null;
            try
            {
                d.Name = ReadProp(store, PkeyFriendlyName) ?? d.Id;
                d.DeviceName = ReadProp(store, PkeyInterfaceName) ?? d.Name;
                d.Kind = ReadProp(store, PkeyDeviceDesc) ?? "";
                uint ff;
                if (uint.TryParse(ReadProp(store, PkeyFormFactor) ?? "", out ff)) d.FormFactor = (int)ff;
                string enumName = (ReadProp(store, PkeyEnumeratorName) ?? "").ToUpperInvariant();
                string parent = (ReadProp(store, PkeyEndpointParent) ?? "").ToUpperInvariant();
                d.HandsFree = enumName == "BTHHFENUM" || parent.Contains("BTHHFENUM");
                d.Bluetooth = d.HandsFree || enumName == "BTHENUM" || parent.Contains("BTHENUM")
                              || parent.Contains("BTHLEENUM") || enumName == "BTHLEENUM";
            }
            finally { Marshal.ReleaseComObject(store); }
            return d;
        }

        static string ReadProp(IPropertyStore store, PropertyKey key)
        {
            PropVariant pv;
            if (store.GetValue(ref key, out pv) != 0) return null;
            try
            {
                switch (pv.vt)
                {
                    case 31: return Marshal.PtrToStringUni(pv.ptr);              // VT_LPWSTR
                    case 19: case 18: case 3: return pv.uintVal.ToString();      // VT_UI4, VT_UI2, VT_I4
                    case 11: return (pv.uintVal & 0xFFFF) != 0 ? "true" : "false"; // VT_BOOL
                    case 72: return ((Guid)Marshal.PtrToStructure(pv.ptr, typeof(Guid))).ToString(); // VT_CLSID
                    default: return null;
                }
            }
            finally { PropVariantClear(ref pv); }
        }

        static void Release(object o)
        {
            if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o);
        }

        static void Check(int hr)
        {
            if (hr != 0) Marshal.ThrowExceptionForHR(hr);
        }
    }
}
