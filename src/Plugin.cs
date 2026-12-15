// Stream Deck plugin: one key that swaps the Windows default output between two devices.
// Holding the key (time is a setting) switches to an optional third "hold" output. The hold
// output is an override: while it is on, headphone disconnects change nothing. A press or
// hold then goes back to the last of output 1/2 used, or to the other one if that is off.
// Bluetooth handling:
//  - a paired device that is switched off is still listed, so it can be picked at any time;
//  - pressing the key while the Bluetooth device is off asks Windows to reconnect it,
//    waits for it, then switches (or shows "Not connected" and changes nothing);
//  - if the Bluetooth device drops while it is the default output, the other device
//    takes over instead of whatever Windows would pick;
//  - devices are matched by ID and then by name, so re-pairing the headphones still works.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace AudioToggle
{
    class Instance
    {
        public string Context;
        public string Action;
        public Dictionary<string, object> Settings = new Dictionary<string, object>();
        public volatile bool Busy;
        public string LastTitle, LastImage;
        public string LastCurrent;        // "A", "B", "C" or null: which output was the default at the last refresh
        public string LastAB;             // the last of output 1/2 that was the default
        public string StatusTitle;        // short status text shown instead of the device name
        public string StatusKind;         // "connecting" or "error"
        public DateTime StatusUntil;
        public Timer HoldTimer;           // fires when the key has been held long enough
        public int PressId;
        public bool KeyHeld, HoldFired;
    }

    class Snapshot
    {
        public List<AudioDevice> Devices;
        public string DefaultId;
    }

    class NotificationClient : IMMNotificationClient
    {
        public int OnDeviceStateChanged(string id, int newState) { Program.Poke(); return 0; }
        public int OnDeviceAdded(string id) { Program.Poke(); return 0; }
        public int OnDeviceRemoved(string id) { Program.Poke(); return 0; }
        public int OnDefaultDeviceChanged(EDataFlow flow, ERole role, string id) { if (flow == EDataFlow.Render) Program.Poke(); return 0; }
        public int OnPropertyValueChanged(string id, PropertyKey key) { return 0; }
    }

    static class Program
    {
        const int ConnectTimeoutMs = 12000;
        const int MessageMs = 2500;

        static ClientWebSocket ws;
        static readonly object SendLock = new object();
        static readonly object StateLock = new object();
        static readonly object LogLock = new object();
        static readonly Dictionary<string, Instance> Instances = new Dictionary<string, Instance>();
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        static NotificationClient notifications;   // kept alive: Windows holds a pointer to it
        static Timer debounce, poll;
        static string piContext, piAction;          // property inspector that is open, if any
        static string logPath;

        [MTAThread]
        static int Main(string[] args)
        {
            logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "plugin.log");
            string mode = args.Length > 0 ? args[0] : "";
            try
            {
                if (mode == "--list") { PrintDevices(); return 0; }
                if (mode == "--dump") { AudioManager.Dump(Console.Out); return 0; }
                if (mode == "--check-bt") { CheckBluetooth(); return 0; }
                if (mode == "--make-images") { Icons.WriteManifestImages(args[1]); return 0; }
            }
            catch (Exception ex) { Console.WriteLine(ex); return 1; }

            string port = Arg(args, "-port"), uuid = Arg(args, "-pluginUUID"), reg = Arg(args, "-registerEvent");
            if (port == null || uuid == null || reg == null)
            {
                Console.WriteLine("Stream Deck starts this program. For tests: --list, --dump, --check-bt");
                return 1;
            }
            try
            {
                if (File.Exists(logPath) && new FileInfo(logPath).Length > 512 * 1024) File.Delete(logPath);
                Log("starting");
                Run(port, uuid, reg).Wait();
            }
            catch (Exception ex) { Log("fatal: " + ex); }
            Log("stopped");
            return 0;
        }

        static async Task Run(string port, string uuid, string registerEvent)
        {
            ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri("ws://127.0.0.1:" + port), CancellationToken.None);
            Send(new Dictionary<string, object> { { "event", registerEvent }, { "uuid", uuid } });

            debounce = new Timer(delegate { RefreshAll(); SendDevicesToOpenInspector(); }, null, Timeout.Infinite, Timeout.Infinite);
            poll = new Timer(delegate { RefreshAll(); }, null, 2000, 2000);
            try
            {
                notifications = new NotificationClient();
                AudioManager.RegisterNotifications(notifications);
            }
            catch (Exception ex) { Log("device notifications unavailable, polling only: " + ex.Message); }

            var buffer = new byte[64 * 1024];
            var message = new MemoryStream();
            while (ws.State == WebSocketState.Open)
            {
                var res = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                if (res.MessageType == WebSocketMessageType.Close) break;
                message.Write(buffer, 0, res.Count);
                if (!res.EndOfMessage) continue;
                string text = Encoding.UTF8.GetString(message.ToArray());
                message.SetLength(0);
                try { Handle(text); }
                catch (Exception ex) { Log("error handling message: " + ex); }
            }
        }

        // ---------- Stream Deck events ----------

        static void Handle(string text)
        {
            var msg = Json.Deserialize<Dictionary<string, object>>(text);
            string ev = Str(msg, "event"), ctx = Str(msg, "context"), action = Str(msg, "action");
            var payload = Dict(msg, "payload");
            Instance inst = null;
            if (ctx != null) lock (StateLock) Instances.TryGetValue(ctx, out inst);

            switch (ev)
            {
                case "willAppear":
                    inst = new Instance { Context = ctx, Action = action, Settings = Dict(payload, "settings") };
                    lock (StateLock) Instances[ctx] = inst;
                    Render(inst, Take());
                    break;
                case "willDisappear":
                    lock (StateLock) Instances.Remove(ctx);
                    break;
                case "didReceiveSettings":
                    if (inst == null) break;
                    inst.Settings = Dict(payload, "settings");
                    inst.LastTitle = inst.LastImage = null;
                    Render(inst, Take());
                    break;
                case "keyDown":
                    if (inst == null) break;
                    inst.Settings = Dict(payload, "settings");
                    // Without a hold output, or inside a multi-action, act at once.
                    if (!Configured(inst, "C") || Bool(payload, "isInMultiAction", false)) Queue(inst, false);
                    else StartHold(inst);
                    break;
                case "keyUp":
                    if (inst != null) EndHold(inst);
                    break;
                case "propertyInspectorDidAppear":
                    piContext = ctx; piAction = action;
                    SendDevices(ctx, action);
                    break;
                case "propertyInspectorDidDisappear":
                    if (piContext == ctx) piContext = null;
                    break;
                case "sendToPlugin":
                    if (Str(payload, "cmd") == "getDevices") SendDevices(ctx, action);
                    break;
            }
        }

        // ---------- Switching ----------

        static void Queue(Instance inst, bool hold)
        {
            ThreadPool.QueueUserWorkItem(delegate { Act(inst, hold); });
        }

        // Key went down: act as a hold if it is still down when the hold time passes.
        static void StartHold(Instance inst)
        {
            lock (inst)
            {
                if (inst.HoldTimer != null) inst.HoldTimer.Dispose();
                inst.KeyHeld = true;
                inst.HoldFired = false;
                int id = ++inst.PressId;
                inst.HoldTimer = new Timer(delegate
                {
                    lock (inst)
                    {
                        if (!inst.KeyHeld || inst.PressId != id || inst.HoldFired) return;
                        inst.HoldFired = true;
                    }
                    Act(inst, true);
                }, null, HoldMs(inst), Timeout.Infinite);
            }
        }

        // Key came up: a press, unless the hold already fired.
        static void EndHold(Instance inst)
        {
            bool press;
            lock (inst)
            {
                if (!inst.KeyHeld) return;
                inst.KeyHeld = false;
                if (inst.HoldTimer != null) { inst.HoldTimer.Dispose(); inst.HoldTimer = null; }
                press = !inst.HoldFired;
            }
            if (press) Queue(inst, false);
        }

        static int HoldMs(Instance inst)
        {
            double seconds = 2;
            object v;
            if (inst.Settings.TryGetValue("holdSeconds", out v) && v != null)
            {
                try { seconds = Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { }
            }
            return (int)(Math.Max(0.3, Math.Min(10, seconds)) * 1000);
        }

        // Press: swap between output 1 and 2. Hold: switch to the hold output.
        // Press or hold while on the hold output: leave it.
        static void Act(Instance inst, bool hold)
        {
            if (inst.Busy) return;
            inst.Busy = true;
            try
            {
                if (!Configured(inst, "A") && !Configured(inst, "B")) { Fail(inst, "Pick outputs"); return; }
                var snap = Take();
                var a = Resolve(inst, snap, "A");
                var b = Resolve(inst, snap, "B");
                var c = Resolve(inst, snap, "C");
                string cur = Which(snap.DefaultId, a, b, c);

                if (cur == "C") { LeaveHoldOutput(inst, snap, a, b); return; }
                if (hold) { EnterHoldOutput(inst, snap, c, cur); return; }

                AudioDevice target;
                string slot;
                if (cur == "A") { target = b; slot = "B"; }
                else if (cur == "B") { target = a; slot = "A"; }
                else if (a != null && a.IsActive) { target = a; slot = "A"; }
                else if (b != null && b.IsActive) { target = b; slot = "B"; }
                else { target = a ?? b; slot = a != null ? "A" : "B"; }
                SwitchTo(inst, snap, target, slot);
            }
            catch (Exception ex)
            {
                Log("switch failed: " + ex);
                Fail(inst, "Error");
            }
            finally
            {
                inst.Busy = false;
                RefreshAll();
            }
        }

        // Remembers which of output 1/2 to come back to, then switches to the hold output.
        static void EnterHoldOutput(Instance inst, Snapshot snap, AudioDevice c, string cur)
        {
            string back = cur ?? inst.LastAB ?? Str(inst.Settings, "lastSlot") ?? "A";
            if (!SwitchTo(inst, snap, c, "C")) return;
            if (Str(inst.Settings, "lastSlot") != back)
            {
                inst.Settings["lastSlot"] = back;
                Send(Event("setSettings", inst.Context, inst.Settings));
            }
        }

        // Back to the last of output 1/2 used. If that one is off (headphones disconnected
        // during the override), go to the other one straight away, without a reconnect attempt.
        static void LeaveHoldOutput(Instance inst, Snapshot snap, AudioDevice a, AudioDevice b)
        {
            string slot = Str(inst.Settings, "lastSlot") ?? inst.LastAB ?? "A";
            var target = slot == "B" ? b : a;
            var other = slot == "B" ? a : b;
            if ((target == null || !target.IsActive) && other != null && other.IsActive)
            {
                target = other;
                slot = slot == "B" ? "A" : "B";
            }
            SwitchTo(inst, snap, target, slot);
        }

        // Makes the device the default output. A Bluetooth device that is off is reconnected
        // first if that setting is on. Shows a message on the key and returns false on failure.
        static bool SwitchTo(Instance inst, Snapshot snap, AudioDevice target, string slot)
        {
            if (target == null)
            {
                string unset = slot == "C" ? "Set hold" : "Pick output " + (slot == "A" ? "1" : "2");
                Fail(inst, Configured(inst, slot) ? "Not found" : unset);
                return false;
            }

            if (!target.IsActive)
            {
                if (target.State == AudioManager.StateDisabled) { Fail(inst, "Disabled"); return false; }
                if (!target.Bluetooth) { Fail(inst, "Unplugged"); return false; }
                if (!Bool(inst.Settings, "autoConnect", true)) { Fail(inst, "Not connected"); return false; }

                ShowStatus(inst, "Connecting", "connecting", ConnectTimeoutMs + 2000, snap);
                string err;
                bool sent = AudioManager.RequestBluetoothReconnect(target.Id, out err);
                Log("reconnect " + target.Name + ": " + (sent ? "requested" : "failed: " + err));
                if (!sent || !AudioManager.WaitUntilActive(target.Id, ConnectTimeoutMs))
                {
                    Fail(inst, "Not connected");
                    return false;
                }
                Thread.Sleep(400);   // let the Bluetooth audio stream settle before routing sound to it
            }

            AudioManager.SetDefaultOutput(target.Id, Bool(inst.Settings, "comms", true));
            Log("switched to " + target.Name + (slot == "C" ? " (hold output)" : ""));
            inst.LastCurrent = slot;
            if (slot != "C") inst.LastAB = slot;
            inst.StatusUntil = DateTime.MinValue;
            return true;
        }

        // When output 1 or 2 goes away (headphones switched off or out of range), Windows
        // picks some other device. Put the other configured output there instead.
        // Not while the hold output is on: that is an override, so nothing changes.
        static bool ApplyFallback(Instance inst, Snapshot snap)
        {
            var a = Resolve(inst, snap, "A");
            var b = Resolve(inst, snap, "B");
            var c = Resolve(inst, snap, "C");
            string cur = Which(snap.DefaultId, a, b, c);
            if (cur == "A" || cur == "B") inst.LastAB = cur;
            string last = inst.LastCurrent;
            inst.LastCurrent = cur;
            if (cur != null || last == null || last == "C" || !Bool(inst.Settings, "fallback", true)) return false;

            var lost = last == "A" ? a : b;
            var other = last == "A" ? b : a;
            if (lost == null || lost.IsActive || other == null || !other.IsActive) return false;

            try
            {
                AudioManager.SetDefaultOutput(other.Id, Bool(inst.Settings, "comms", true));
                inst.LastCurrent = inst.LastAB = last == "A" ? "B" : "A";
                Log(lost.Name + " disconnected; switched to " + other.Name);
                return true;
            }
            catch (Exception ex) { Log("fallback failed: " + ex.Message); return false; }
        }

        static void Fail(Instance inst, string text)
        {
            Send(Event("showAlert", inst.Context));
            ShowStatus(inst, text, "error", MessageMs, null);
        }

        static void ShowStatus(Instance inst, string text, string kind, int ms, Snapshot snap)
        {
            inst.StatusTitle = text;
            inst.StatusKind = kind;
            inst.StatusUntil = DateTime.UtcNow.AddMilliseconds(ms);
            Render(inst, snap ?? Take());
        }

        // ---------- Key rendering ----------

        public static void Poke()
        {
            if (debounce != null) debounce.Change(300, Timeout.Infinite);
        }

        static void RefreshAll()
        {
            Snapshot snap;
            try { snap = Take(); }
            catch (Exception ex) { Log("refresh failed: " + ex.Message); return; }
            List<Instance> list;
            lock (StateLock) list = Instances.Values.ToList();
            bool changed = false;
            foreach (var inst in list)
            {
                if (inst.Busy) continue;
                if (ApplyFallback(inst, snap)) changed = true;
            }
            if (changed)
            {
                try { snap = Take(); } catch { return; }
            }
            foreach (var inst in list)
            {
                if (!inst.Busy) Render(inst, snap);
            }
        }

        static void Render(Instance inst, Snapshot snap)
        {
            var a = Resolve(inst, snap, "A");
            var b = Resolve(inst, snap, "B");
            var c = Resolve(inst, snap, "C");
            string cur = Which(snap.DefaultId, a, b, c);
            var btDev = new[] { a, b, c }.FirstOrDefault(d => d != null && d.Bluetooth);
            int badge = btDev == null ? Icons.BadgeNone : btDev.IsActive ? Icons.BadgeOn : Icons.BadgeOff;

            string title, image;
            bool statusActive = inst.StatusUntil > DateTime.UtcNow;
            if (statusActive && inst.StatusKind == "connecting")
            {
                title = inst.StatusTitle;
                image = Icons.Key(Icons.GlyphFor(btDev), Icons.Busy, Icons.BadgeBusy);
            }
            else if (statusActive)
            {
                title = inst.StatusTitle;
                image = Icons.Key(Icons.GlyphAlert, Icons.Error, badge);
            }
            else if (!Configured(inst, "A") && !Configured(inst, "B"))
            {
                title = "Set up";
                image = Icons.Key(Icons.GlyphSettings, Icons.Neutral, Icons.BadgeNone);
            }
            else if (cur == "A")
            {
                title = Label(inst, "A", a);
                image = Icons.Key(Icons.GlyphFor(a), Icons.ColorA, badge);
            }
            else if (cur == "B")
            {
                title = Label(inst, "B", b);
                image = Icons.Key(Icons.GlyphFor(b), Icons.ColorB, badge);
            }
            else if (cur == "C")
            {
                title = Label(inst, "C", c);
                image = Icons.Key(Icons.GlyphFor(c), Icons.ColorC, badge, true);
            }
            else
            {
                title = "Other";
                image = Icons.Key(Icons.GlyphVolume, Icons.Neutral, badge);
            }

            if (!Bool(inst.Settings, "showLabel", true) && !statusActive) title = "";
            if (title != inst.LastTitle)
            {
                inst.LastTitle = title;
                Send(Event("setTitle", inst.Context, new Dictionary<string, object> { { "title", title }, { "target", 0 } }));
            }
            if (image != inst.LastImage)
            {
                inst.LastImage = image;
                Send(Event("setImage", inst.Context, new Dictionary<string, object> { { "image", image }, { "target", 0 } }));
            }
        }

        static string Label(Instance inst, string slot, AudioDevice d)
        {
            string custom = Str(inst.Settings, "label" + slot);
            if (!string.IsNullOrWhiteSpace(custom)) return custom.Trim();
            string name = DefaultLabel(d);
            return name.Length > 11 ? name.Substring(0, 10).TrimEnd() + "…" : name;
        }

        // "Headphones (WH-1000XM4)" -> "WH-1000XM4"; "LG ULTRAWIDE (NVIDIA High Definition Audio)" -> "LG ULTRAWIDE"
        public static string DefaultLabel(AudioDevice d)
        {
            if (d == null) return "";
            string[] generic = { "headphones", "speakers", "headset", "digital output", "line out", "speaker", "earphones" };
            if (generic.Contains((d.Kind ?? "").Trim().ToLowerInvariant())) return d.DeviceName;
            return string.IsNullOrEmpty(d.Kind) ? d.Name : d.Kind;
        }

        // ---------- Property inspector ----------

        static void SendDevicesToOpenInspector()
        {
            string ctx = piContext, action = piAction;
            if (ctx != null) SendDevices(ctx, action);
        }

        static void SendDevices(string ctx, string action)
        {
            Snapshot snap;
            try { snap = Take(); }
            catch (Exception ex) { Log("device list failed: " + ex.Message); return; }
            var list = snap.Devices.Select(d => (object)new Dictionary<string, object> {
                { "id", d.Id }, { "name", d.Name }, { "label", DefaultLabel(d) }, { "state", d.State },
                { "bluetooth", d.Bluetooth }, { "handsFree", d.HandsFree }, { "isDefault", d.Id == snap.DefaultId }
            }).ToList();
            Send(new Dictionary<string, object> {
                { "event", "sendToPropertyInspector" }, { "context", ctx }, { "action", action },
                { "payload", new Dictionary<string, object> { { "cmd", "devices" }, { "devices", list } } }
            });
        }

        // ---------- Device matching ----------

        static Snapshot Take()
        {
            return new Snapshot { Devices = AudioManager.GetOutputDevices(), DefaultId = AudioManager.GetDefaultOutputId() };
        }

        static bool Configured(Instance inst, string slot)
        {
            return !string.IsNullOrEmpty(Str(inst.Settings, "device" + slot + "Id"))
                || !string.IsNullOrEmpty(Str(inst.Settings, "device" + slot + "Name"));
        }

        // Finds the device by ID, then by name. A name match means the device got a new ID
        // (for example after re-pairing Bluetooth headphones), so the new ID is saved.
        static AudioDevice Resolve(Instance inst, Snapshot snap, string slot)
        {
            string id = Str(inst.Settings, "device" + slot + "Id");
            string name = Str(inst.Settings, "device" + slot + "Name");
            if (!string.IsNullOrEmpty(id))
            {
                var byId = snap.Devices.FirstOrDefault(d => d.Id == id);
                if (byId != null) return byId;
            }
            if (string.IsNullOrEmpty(name)) return null;
            var byName = snap.Devices
                .Where(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase))
                .OrderBy(d => d.IsActive ? 0 : 1).FirstOrDefault();
            if (byName != null && byName.Id != id)
            {
                Log("device '" + name + "' has a new ID, saving it");
                inst.Settings["device" + slot + "Id"] = byName.Id;
                Send(Event("setSettings", inst.Context, inst.Settings));
            }
            return byName;
        }

        static string Which(string defaultId, AudioDevice a, AudioDevice b, AudioDevice c)
        {
            if (defaultId == null) return null;
            if (a != null && a.Id == defaultId) return "A";
            if (b != null && b.Id == defaultId) return "B";
            if (c != null && c.Id == defaultId) return "C";
            return null;
        }

        // ---------- Plumbing ----------

        static Dictionary<string, object> Event(string ev, string ctx, object payload = null)
        {
            var d = new Dictionary<string, object> { { "event", ev }, { "context", ctx } };
            if (payload != null) d["payload"] = payload;
            return d;
        }

        static void Send(object msg)
        {
            var bytes = Encoding.UTF8.GetBytes(Json.Serialize(msg));
            lock (SendLock)
            {
                try
                {
                    if (ws != null && ws.State == WebSocketState.Open)
                        ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None).Wait();
                }
                catch (Exception ex) { Log("send failed: " + ex.Message); }
            }
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) && v != null ? v.ToString() : null;
        }

        static bool Bool(Dictionary<string, object> d, string key, bool def)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return def;
            if (v is bool) return (bool)v;
            bool b;
            return bool.TryParse(v.ToString(), out b) ? b : def;
        }

        static Dictionary<string, object> Dict(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v is Dictionary<string, object>) return (Dictionary<string, object>)v;
            return new Dictionary<string, object>();
        }

        static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static void Log(string text)
        {
            lock (LogLock)
            {
                try { File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + text + Environment.NewLine); }
                catch { }
            }
        }

        // ---------- Command-line tests ----------

        static void PrintDevices()
        {
            string def = AudioManager.GetDefaultOutputId();
            foreach (var d in AudioManager.GetOutputDevices())
            {
                string state = d.State == 1 ? "active" : d.State == 2 ? "disabled" : d.State == 4 ? "not present" : "unplugged";
                Console.WriteLine((d.Id == def ? "* " : "  ") + d.Name + "  [" + state + (d.Bluetooth ? ", bluetooth" : "")
                    + (d.HandsFree ? ", hands-free" : "") + "]  label=" + DefaultLabel(d));
            }
        }

        // Checks that each Bluetooth output can reach its driver, without connecting anything.
        static void CheckBluetooth()
        {
            foreach (var d in AudioManager.GetOutputDevices().Where(x => x.Bluetooth))
            {
                string err;
                bool ok = AudioManager.CanRequestBluetoothReconnect(d.Id, out err);
                Console.WriteLine(d.Name + ": " + (ok ? "reconnect available" : "reconnect unavailable: " + err));
            }
        }
    }
}
