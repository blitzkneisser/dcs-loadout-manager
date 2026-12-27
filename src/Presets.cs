// The preset files of DCS. Built-in ones are only read; the own ones are in Saved Games\DCS\MissionEditor\UnitPayloads, the Mission Editor
// and the rearming window of the ground crew both use them. Rules of DCS that this file follows (me_loadoututils.lua):
//   - every file in that folder is loaded, so backups never go there; of two files for one aircraft only the last one counts
//   - an own preset with the name of a built-in one replaces it; built-in ones cannot be deleted
//   - names must not contain quotes; task -1 = offered for every mission; station list must be 1, 2, 3... without gaps
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LoadoutManager
{
    public class Mount { public string Clsid; public LuaTable Raw; public Mount(string clsid, LuaTable raw) { Clsid = clsid; Raw = raw; } }       // Raw: the entry of the file with its settings (fuze, laser code...)

    public class Preset
    {
        public string Name = "", Title = ""; public SortedDictionary<int, Mount> Mounts = new SortedDictionary<int, Mount>(); public List<int> Tasks = new List<int>();
        public LuaTable Source; public bool Own; public Preset BuiltIn;       // BuiltIn: the preset of DCS that this one replaces
        public override string ToString() { return Title; }

        public static Preset From(LuaTable t, bool own)
        {
            Preset p = new Preset(); p.Source = t; p.Own = own; p.Name = t.Str("name"); p.Title = t.Str("displayName"); if (p.Title.Length == 0) p.Title = p.Name;
            foreach (LuaTable m in t.List("pylons")) { int n = (int)LuaTable.ToNum(m["num"], -1); if (n >= 0 && m.Str("CLSID").Length > 0) p.Mounts[n] = new Mount(m.Str("CLSID"), m); }
            LuaTable k = t.Table("tasks"); if (k != null) foreach (KeyValuePair<object, object> kv in k.Items) { int v = (int)LuaTable.ToNum(kv.Value, -99); if (v != -99 && !p.Tasks.Contains(v)) p.Tasks.Add(v); }
            return p;
        }
        public Preset Copy() { Preset p = (Preset)MemberwiseClone(); p.Mounts = new SortedDictionary<int, Mount>(Mounts); p.Tasks = new List<int>(Tasks); return p; }

        public bool Same(Preset o)
        {
            if (o == null || o.Title != Title || o.Mounts.Count != Mounts.Count || o.Tasks.Count != Tasks.Count) return false;
            foreach (int t in Tasks) if (!o.Tasks.Contains(t)) return false;
            foreach (KeyValuePair<int, Mount> m in Mounts) { Mount q; if (!o.Mounts.TryGetValue(m.Key, out q) || q.Clsid != m.Value.Clsid || Settings(q) != Settings(m.Value)) return false; }
            return true;
        }
        static string Settings(Mount m) { object s = m.Raw == null ? null : m.Raw["settings"]; return s is LuaTable ? LuaWriter.File("s", (LuaTable)s) : ""; }
        public static bool HasSettings(Mount m) { return Settings(m).Length > 0 && m.Raw.Table("settings").Count > 0; }

        // The table for the file; keys that this app does not know stay.
        public LuaTable ToLua()
        {
            LuaTable t = new LuaTable(); if (Source != null) foreach (KeyValuePair<object, object> kv in Source.Items) t.Add(kv.Key, kv.Value);
            t.Add("displayName", Title); t.Add("name", Name); LuaTable py = new LuaTable(), ta = new LuaTable(); double n = 1;
            foreach (KeyValuePair<int, Mount> m in Mounts)
            {
                LuaTable e = new LuaTable(); if (m.Value.Raw != null) foreach (KeyValuePair<object, object> kv in m.Value.Raw.Items) e.Add(kv.Key, kv.Value);
                e.Add("CLSID", m.Value.Clsid); e.Add("num", (double)m.Key); py.Add(n++, e);
            }
            n = 1; foreach (int k in Tasks) ta.Add(n++, (double)k); t.Add("pylons", py); t.Add("tasks", ta); return t;
        }
    }

    public class PresetException : Exception { public PresetException(string m) : base(m) { } }

    public class PresetStore
    {
        class OwnFile { public string Path; public List<Preset> Presets = new List<Preset>(); }
        readonly Dictionary<string, List<Preset>> builtIn = new Dictionary<string, List<Preset>>(StringComparer.Ordinal); readonly Dictionary<string, string> fileNames = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, OwnFile> own = new Dictionary<string, OwnFile>(StringComparer.Ordinal);
        public readonly HashSet<string> Unreadable = new HashSet<string>();      // aircraft whose built-in presets are a Lua program instead of a table
        public readonly List<string> Problems = new List<string>(); public readonly string Folder, BackupFolder;

        public static string FolderIn(string saved) { return Path.Combine(saved, "MissionEditor", "UnitPayloads"); }

        public PresetStore(string dcs, string saved, string backup)
        {
            Folder = saved.Length == 0 ? "" : FolderIn(saved); BackupFolder = backup;
            if (dcs.Length > 0) ReadBuiltIn(dcs, saved);
            if (Folder.Length > 0 && Directory.Exists(Folder)) foreach (string f in Files(Folder)) ReadOwn(f);
        }

        static List<string> Files(string dir) { List<string> l = new List<string>(); try { l.AddRange(Directory.GetFiles(dir)); } catch { } l.Sort(StringComparer.OrdinalIgnoreCase); return l; }

        void ReadBuiltIn(string dcs, string saved)
        {
            Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);        // a module file replaces the general one of the same name
            foreach (string f in Files(Path.Combine(dcs, "MissionEditor", "data", "scripts", "UnitPayloads"))) files[Path.GetFileName(f)] = f;
            foreach (string root in new string[] { Path.Combine(dcs, "CoreMods"), Path.Combine(dcs, "Mods"), saved.Length > 0 ? Path.Combine(saved, "Mods") : "" })
                if (root.Length > 0) foreach (string d in Find(root, "UnitPayloads", 4)) foreach (string f in Files(d)) files[Path.GetFileName(f)] = f;
            foreach (KeyValuePair<string, string> kv in files)
            {
                if (!kv.Key.EndsWith(".lua", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    Encoding e; LuaTable t = Parse(kv.Value, out e, Missions); string type = TypeOf(t); if (type.Length == 0) continue; List<Preset> l = new List<Preset>();
                    foreach (LuaTable p in t.List("payloads")) l.Add(Preset.From(p, false)); builtIn[type] = l; fileNames[type] = kv.Key;
                }
                catch (Exception x) { Unreadable.Add(Path.GetFileNameWithoutExtension(kv.Key)); Log.Write("built-in presets " + kv.Value + ": " + x.Message); }
            }
        }

        // Folders of that name at most so many levels below root (the modules of DCS have thousands of folders further down).
        public static List<string> Find(string root, string name, int levels)
        {
            List<string> r = new List<string>(); string[] dirs; try { if (!Directory.Exists(root)) return r; dirs = Directory.GetDirectories(root); } catch { return r; }
            foreach (string d in dirs) { if (string.Equals(Path.GetFileName(d), name, StringComparison.OrdinalIgnoreCase)) r.Add(d); else if (levels > 1) r.AddRange(Find(d, name, levels - 1)); }
            return r;
        }

        static string TypeOf(LuaTable t) { string s = t.Str("unitType"); return s.Length > 0 ? s : t.Str("name"); }
        public static string MissionName(int id) { foreach (KeyValuePair<string, object> k in Missions) if ((int)(double)k.Value == id) return k.Key == "FighterSweep" ? "Fighter Sweep" : k.Key == "AntishipStrike" ? "Antiship Strike" : k.Key.Replace("Attack", " Attack").Replace("Strike", " Strike"); return "Mission " + id; }
        static readonly Dictionary<string, object> Missions = MissionNames();
        static Dictionary<string, object> MissionNames()
        {
            Dictionary<string, object> d = new Dictionary<string, object>(); string[] n = { "Intercept", "CAP", "Refueling", "AWACS", "Nothing", "AFAC", "Reconnaissance", "Escort", "FighterSweep", "SEAD", "AntishipStrike", "CAS", "GroundAttack", "PinpointStrike", "RunwayAttack", "Transport" }; int[] v = { 10, 11, 13, 14, 15, 16, 17, 18, 19, 29, 30, 31, 32, 33, 34, 35 };
            for (int i = 0; i < n.Length; i++) d[n[i]] = (double)v[i]; return d;
        }
        static LuaTable Parse(string file, out Encoding enc) { return Parse(file, out enc, null); }
        static LuaTable Parse(string file, out Encoding enc, Dictionary<string, object> words)
        {
            byte[] b = File.ReadAllBytes(file); string s; enc = new UTF8Encoding(false, true);
            try { s = enc.GetString(b); } catch (DecoderFallbackException) { enc = Encoding.GetEncoding(28591); s = enc.GetString(b); }
            LuaTable t = LuaReader.ParseTable(s, "unitPayloads", words); if (t.Table("payloads") == null) throw new LuaException("No presets found"); return t;
        }

        void ReadOwn(string f)
        {
            try
            {
                Encoding e; LuaTable t = Parse(f, out e); string type = TypeOf(t); if (type.Length == 0) throw new LuaException("No aircraft named");
                OwnFile o = new OwnFile(); o.Path = f; foreach (LuaTable p in t.List("payloads")) o.Presets.Add(Preset.From(p, true));
                if (own.ContainsKey(type)) Problems.Add("Two files hold presets for " + type + ": " + Path.GetFileName(own[type].Path) + " and " + Path.GetFileName(f) + ". DCS uses only one of them.");
                own[type] = o;
            }
            catch (Exception x) { Problems.Add(Path.GetFileName(f) + " could not be read and stays untouched (" + x.Message + ")."); Log.Write("own presets " + f + ": " + x.Message); }
        }

        public ICollection<string> Types { get { HashSet<string> s = new HashSet<string>(own.Keys); s.UnionWith(builtIn.Keys); return s; } }
        public int OwnCount(string type) { OwnFile o; return own.TryGetValue(type, out o) ? o.Presets.Count : 0; }

        // Own presets first, then those of DCS that are not replaced.
        public List<Preset> For(string type)
        {
            List<Preset> r = new List<Preset>(), b; OwnFile o; builtIn.TryGetValue(type, out b); HashSet<string> names = new HashSet<string>();
            if (own.TryGetValue(type, out o)) foreach (Preset p in o.Presets) { p.BuiltIn = b == null ? null : b.Find(delegate(Preset q) { return q.Name == p.Name; }); r.Add(p); names.Add(p.Name); }
            if (b != null) foreach (Preset p in b) if (!names.Contains(p.Name)) r.Add(p);
            return r;
        }

        public static string NameProblem(string name)
        {
            if (name.Trim().Length == 0) return "The preset needs a name."; if (name.IndexOfAny(new char[] { '"', '\'', '\\' }) >= 0) return "DCS does not allow quotation marks or backslashes in the name.";
            foreach (char c in name) if (char.IsControl(c)) return "The name contains a character that cannot be used."; return null;
        }

        string PathFor(string type)
        {
            OwnFile o; if (own.TryGetValue(type, out o)) return o.Path; string n; if (!fileNames.TryGetValue(type, out n)) n = type + ".lua";
            foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_'); return Path.Combine(Folder, n);
        }

        // Writes one preset. before = the version it was loaded from (null for a new one): when the file has something else by now, nothing is written.
        public Preset Save(string type, Preset before, Preset p)
        {
            string bad = NameProblem(p.Name); if (bad != null) throw new PresetException(bad);
            bool wasOwn = before != null && before.Own; string old = wasOwn ? before.Name : null;
            Change(type, delegate(List<LuaTable> l)
            {
                int at = wasOwn ? Index(l, old) : -1; if (wasOwn) Unchanged(l, at, before);
                int other = Index(l, p.Name); if (other >= 0 && other != at) throw new PresetException("There is already a preset with the name \"" + p.Name + "\".");
                if (at >= 0) l[at] = p.ToLua(); else l.Add(p.ToLua());
            });
            return own[type].Presets.Find(delegate(Preset q) { return q.Name == p.Name; });
        }
        public void Delete(string type, Preset p) { Change(type, delegate(List<LuaTable> l) { int at = Index(l, p.Name); Unchanged(l, at, p); l.RemoveAt(at); }); }

        static int Index(List<LuaTable> l, string name) { return l.FindIndex(delegate(LuaTable t) { return t.Str("name") == name; }); }
        static void Unchanged(List<LuaTable> l, int at, Preset p) { if (at < 0 || !Preset.From(l[at], true).Same(Preset.From(p.Source, true))) throw new PresetException("DCS or another program has changed this preset in the meantime. Nothing was written. Press F5 to read the files again."); }

        void Change(string type, Action<List<LuaTable>> edit)
        {
            if (Folder.Length == 0) throw new PresetException("The Saved Games folder of DCS is not known yet. Choose it with \"Folders\"."); string path = PathFor(type); LuaTable file; Encoding enc = new UTF8Encoding(false); bool exists = File.Exists(path);
            if (exists)
            {
                try { file = Parse(path, out enc); } catch (Exception x) { throw new PresetException(Path.GetFileName(path) + " cannot be read (" + x.Message + "). It stays as it is, nothing was written."); }
                if (TypeOf(file) != type) throw new PresetException(Path.GetFileName(path) + " belongs to another aircraft (" + TypeOf(file) + "). Nothing was written.");
            }
            else { file = new LuaTable(); file.Add("name", type); file.Add("payloads", new LuaTable()); file.Add("tasks", new LuaTable()); file.Add("unitType", type); }
            List<LuaTable> l = file.List("payloads"); edit(l);
            if (exists) Backup(path);
            if (l.Count == 0) File.Delete(path);                                // as DCS does it: no presets, no file
            else
            {
                LuaTable t = new LuaTable(); double n = 1; foreach (LuaTable p in l) t.Add(n++, p); file.Add("payloads", t); string s = LuaWriter.File("unitPayloads", file);
                LuaReader.ParseTable(s, "unitPayloads"); if (enc.CodePage == 28591 && enc.GetString(enc.GetBytes(s)) != s) enc = new UTF8Encoding(false);
                Directory.CreateDirectory(Folder); string tmp = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(path)), "LoadoutManager.tmp");      // not in the folder that DCS reads
                File.WriteAllBytes(tmp, enc.GetBytes(s)); if (exists) File.Replace(tmp, path, null); else File.Move(tmp, path);
            }
            own.Remove(type); if (File.Exists(path)) ReadOwn(path);
        }

        void Backup(string path)
        {
            try
            {
                Directory.CreateDirectory(BackupFolder); string stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss"), to; int i = 0;
                do to = Path.Combine(BackupFolder, stamp + (i++ > 0 ? "-" + i : "") + "_" + Path.GetFileName(path)); while (File.Exists(to)); File.Copy(path, to);
            }
            catch (Exception x) { throw new PresetException("The backup could not be written, so nothing was changed.\n" + x.Message); }
        }
    }
}
