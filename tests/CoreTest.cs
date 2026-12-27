// Tests without a window. CoreTest.exe <work folder> [DCS World folder] [Saved Games\DCS folder, only read]
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LoadoutManager;

static class CoreTest
{
    static int fails; static void Check(string what, bool ok) { Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what); if (!ok) fails++; }
    static bool Throws(Action a) { try { a(); return false; } catch (PresetException) { return true; } }
    static Preset New(string name, params string[] m) { Preset p = new Preset(); p.Name = p.Title = name; p.Own = true; p.Tasks.Add(-1); for (int i = 0; i < m.Length; i += 2) p.Mounts[int.Parse(m[i])] = new Mount(m[i + 1], null); return p; }
    static Preset Get(PresetStore s, string type, string name) { return s.For(type).Find(delegate(Preset p) { return p.Name == name; }); }
    static int Count(string dir) { return Directory.Exists(dir) ? Directory.GetFiles(dir).Length : 0; }

    const string Sample = "local unitPayloads = {\n\t[\"name\"] = \"UH-1H\",\n\t[\"payloads\"] = {\n\t\t[1] = {\n\t\t\t[\"displayName\"] = \"Gr\u00fcn\",\n\t\t\t[\"extra\"] = \"stays\",\n\t\t\t[\"name\"] = \"Gr\u00fcn\",\n\t\t\t[\"pylons\"] = {\n\t\t\t\t[1] = {\n\t\t\t\t\t[\"CLSID\"] = \"XM158_M151\",\n\t\t\t\t\t[\"num\"] = 5,\n\t\t\t\t\t[\"settings\"] = {\n\t\t\t\t\t\t[\"fuze\"] = 1.5,\n\t\t\t\t\t},\n\t\t\t\t},\n\t\t\t\t[2] = {\n\t\t\t\t\t[\"CLSID\"] = \"M134_L\",\n\t\t\t\t\t[\"num\"] = 1,\n\t\t\t\t},\n\t\t\t},\n\t\t\t[\"tasks\"] = {\n\t\t\t\t[1] = 32,\n\t\t\t},\n\t\t},\n\t},\n\t[\"tasks\"] = {\n\t},\n\t[\"unitType\"] = \"UH-1H\",\n}\nreturn unitPayloads\n";

    static int Main(string[] a)
    {
        string work = Path.GetFullPath(a[0]), saved = Path.Combine(work, "saved"), back = Path.Combine(work, "backup"); Log.FilePath = Path.Combine(work, "test.log"); foreach (string d in new string[] { saved, back }) if (Directory.Exists(d)) Directory.Delete(d, true);
        string dir = PresetStore.FolderIn(saved), file = Path.Combine(dir, "UH-1H.lua"); Directory.CreateDirectory(dir); File.WriteAllText(file, Sample, new UTF8Encoding(false));

        Check("Lua round trip is the layout of DCS", LuaWriter.File("unitPayloads", LuaReader.ParseTable(Sample, "unitPayloads")) == Sample);
        LuaTable prog = LuaReader.ParseTable("local a,b = 1,2\nlocal M = \"{X}\"\nlocal unitPayloads = { [\"payloads\"] = { { [\"CLSID\"] = M, [\"num\"] = b, [\"t\"] = { [1] = CAP, [2] = WHAT } } } }\nreturn unitPayloads", "unitPayloads", new Dictionary<string, object> { { "CAP", 11.0 } }); LuaTable first = prog.List("payloads")[0]; Check("names instead of values are read", first.Str("CLSID") == "{X}" && LuaTable.ToNum(first["num"], 0) == 2 && Preset.From(LuaReader.ParseTable("x = { [\"tasks\"] = { CAP, WHAT } }", "x", new Dictionary<string, object> { { "CAP", 11.0 } }), false).Tasks.Count == 1);
        Catalog c = Catalog.Load(null); Check("tables: " + c.Aircraft.Count + " aircraft, " + c.Weapons.Count + " weapons", c.Aircraft.Count > 100 && c.Weapons.Count > 2000);
        int none = 0, marks = 0, stations = 0; foreach (Weapon w in c.Weapons.Values) if (w.Info.Effect.Length == 0 || Array.IndexOf(Catalog.Categories, w.Info.Category) < 0) { none++; Console.WriteLine("  no text: " + w.Name); } Check("every weapon has a description", none == 0);
        foreach (Aircraft x in c.Aircraft.Values) foreach (Station s in x.Stations) { stations++; if (s.X >= 0) marks++; } Check("places on pictures: " + marks + " of " + stations + " stations", marks > stations * 0.8);
        foreach (string[] t in new string[][] { new string[] { "A-10C_2", "1", "11" }, new string[] { "A-10C_2", "3", "9" }, new string[] { "A-10C_2", "5", "7" }, new string[] { "UH-1H", "1", "6" }, new string[] { "F-16C_50", "3", "7" }, new string[] { "F-16C_50", "4", "6" }, new string[] { "FA-18C_hornet", "2", "8" }, new string[] { "Su-25T", "1", "11" }, new string[] { "Ka-50_3", "1", "4" }, new string[] { "AH-64D_BLK_II", "1", "4" } })
        { Aircraft x = c.Aircraft[t[0]]; Station o = x.Opposite(x.Station(int.Parse(t[1]))); Check("opposite of " + t[0] + " station " + t[1] + " is " + (o == null ? "-" : o.Number.ToString()), o != null && o.Number == int.Parse(t[2])); }
        foreach (Aircraft x in c.Aircraft.Values) foreach (Station s in x.Stations) { Station o = x.Opposite(s); if (o != null && x.Opposite(o) != s) Console.WriteLine("  one-sided: " + x.Id + " " + s.Number + " > " + o.Number); }
        Aircraft huey = c.Aircraft["UH-1H"]; foreach (Station s in huey.Stations) foreach (Weapon w in s.Weapons) { Station o = huey.Opposite(s); if (o == null) continue; Weapon m = c.Mirror(w, o, false); if (m == null || !o.Allows(m.Clsid)) Console.WriteLine("  no partner: UH-1H " + s.Number + " " + w.Name); }

        PresetStore st = new PresetStore("", saved, back); Preset g = Get(st, "UH-1H", "Gr\u00fcn"); Check("own preset read", g != null && g.Mounts.Count == 2 && g.Tasks.Count == 1 && g.Own);
        Preset e = g.Copy(); e.Mounts[2] = new Mount("M134_L", null); Check("change is seen", !e.Same(g) && g.Copy().Same(g)); st.Save("UH-1H", g, e); string text = File.ReadAllText(file, Encoding.UTF8);
        Check("saved: new station, settings, unknown keys and umlaut stay", text.Contains("[\"num\"] = 2") && text.Contains("[\"fuze\"] = 1.5") && text.Contains("\"stays\"") && text.Contains("Gr\u00fcn") && text.StartsWith("local unitPayloads = {\n\t[\"name\"]")); Check("backup is the old file", Count(back) == 1 && File.ReadAllText(Directory.GetFiles(back)[0]) == Sample);
        Check("old version is refused", Throws(delegate { st.Save("UH-1H", g, e); }) && File.ReadAllText(file) == text); st.Save("UH-1H", null, New("Second", "1", "M134_L")); Check("second preset", new PresetStore("", saved, back).OwnCount("UH-1H") == 2);
        Preset two = Get(st, "UH-1H", "Second"), r = two.Copy(); r.Name = r.Title = "Gr\u00fcn"; Check("double name is refused", Throws(delegate { st.Save("UH-1H", two, r); })); r.Name = r.Title = "Renamed"; st.Save("UH-1H", two, r); Check("rename", Get(st, "UH-1H", "Second") == null && Get(st, "UH-1H", "Renamed") != null && st.OwnCount("UH-1H") == 2);
        Check("quotes are refused", Throws(delegate { st.Save("UH-1H", null, New("a \"b\"")); }) && Throws(delegate { st.Save("UH-1H", null, New(" ")); }));
        st.Delete("UH-1H", Get(st, "UH-1H", "Renamed")); st.Delete("UH-1H", Get(st, "UH-1H", "Gr\u00fcn")); Check("last preset gone: file gone, backups there", !File.Exists(file) && Count(back) == 5 && st.For("UH-1H").Count == 0);
        st.Save("Mod/Plane", null, New("X", "1", "{A}")); Check("new file for an unknown type", File.Exists(Path.Combine(dir, "Mod_Plane.lua")) && new PresetStore("", saved, back).OwnCount("Mod/Plane") == 1); Aircraft mod = c.FromPresets("Mod/Plane", st.For("Mod/Plane")); Check("unknown aircraft from its presets", mod.Stations.Count == 1 && !mod.Known);
        File.WriteAllText(file, "local unitPayloads = { broken"); st = new PresetStore("", saved, back); Check("broken file: reported, not overwritten", st.Problems.Count == 1 && Throws(delegate { st.Save("UH-1H", null, New("Y", "1", "M134_L")); }) && File.ReadAllText(file) == "local unitPayloads = { broken");
        File.WriteAllBytes(file, Encoding.GetEncoding(28591).GetBytes(Sample)); st = new PresetStore("", saved, back); g = Get(st, "UH-1H", "Gr\u00fcn"); e = g.Copy(); e.Mounts.Remove(1); st.Save("UH-1H", g, e); Check("Latin-1 file stays Latin-1", Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(file)).Contains("Gr\u00fcn")); Check("no temporary file is left", Count(Path.GetDirectoryName(dir)) == 0);

        if (a.Length > 1 && a[1].Length > 0)
        {
            DateTime t0 = DateTime.Now; st = new PresetStore(a[1], "", back); int n = 0, unknown = 0, off = 0; HashSet<string> types = new HashSet<string>();
            foreach (string t in st.Types)
            {
                Aircraft x; if (!c.Aircraft.TryGetValue(t, out x)) { types.Add(t); continue; }
                foreach (Preset p in st.For(t)) { n++; LuaTable q = LuaReader.ParseTable(LuaWriter.File("unitPayloads", p.ToLua()), "unitPayloads"); if (!Preset.From(q, false).Same(p)) Check("round trip " + t + " " + p.Name, false); foreach (KeyValuePair<int, Mount> m in p.Mounts) { if (!c.Weapons.ContainsKey(m.Value.Clsid)) unknown++; else if (x.Station(m.Key) == null || !x.Station(m.Key).Allows(m.Value.Clsid)) off++; } }
            }
            Console.WriteLine("  not readable: " + string.Join(", ", new List<string>(st.Unreadable).ToArray())); Console.WriteLine("  " + n + " presets of DCS in " + (int)(DateTime.Now - t0).TotalMilliseconds + " ms; weapons not in the tables " + unknown + ", not allowed by the tables " + off + "; aircraft not in the tables: " + string.Join(", ", new List<string>(types).ToArray())); Check("presets of DCS read", n > 1000);
        }
        if (a.Length > 2)
        {
            Directory.Delete(saved, true); Directory.CreateDirectory(dir); foreach (string f in Directory.GetFiles(PresetStore.FolderIn(a[2]))) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
            foreach (string f in Directory.GetFiles(dir)) { string s = File.ReadAllText(f); Check("own file " + Path.GetFileName(f) + " round trip", LuaWriter.File("unitPayloads", LuaReader.ParseTable(s, "unitPayloads")) == s.Replace("\r\n", "\n")); }
            st = new PresetStore(a[1], saved, back); foreach (string t in st.Types) if (st.OwnCount(t) > 0) foreach (Preset p in st.For(t)) if (p.Own) { bool ok = true; foreach (KeyValuePair<int, Mount> m in p.Mounts) { Station s = c.Aircraft[t].Station(m.Key); if (s == null || !s.Allows(m.Value.Clsid)) { ok = false; Console.WriteLine("  " + t + " " + p.Name + " " + m.Key + " " + m.Value.Clsid); } } Check(t + " \"" + p.Title + "\": all stations known", ok); }
        }
        Console.WriteLine(fails == 0 ? "all passed" : fails + " FAILED"); return fails == 0 ? 0 : 1;
    }
}
