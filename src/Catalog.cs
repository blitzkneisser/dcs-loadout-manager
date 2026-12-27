// What can be mounted where: aircraft, stations and weapons. Built from the tables inside the exe (data\*.tsv), or from the exact list
// that the export script wrote inside DCS (data\export_hook.lua). The format of the rows is described in tools\make_data.py.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace LoadoutManager
{
    public class WeaponInfo { public string Category = "Other", Effect = "", Guidance = "-", Best = "", Needs = ""; public Regex Rx; }

    public class Weapon
    {
        public string Clsid, Name, Picture = ""; public double Kg; public WeaponInfo Info; public bool Known = true;
        public override string ToString() { return Name; }
    }

    // A mounted weapon may need (or rule out) something on another station.
    public class Rule { public Weapon Weapon; public bool Required, Any; public int Other; public List<string> Clsids = new List<string>(); }

    public class Station
    {
        public int Number; public string Label = ""; public double? Z; public int X = -1, Y = -1;                  // Z: metres to the right, X, Y: place on the picture
        public List<Weapon> Weapons = new List<Weapon>(); public HashSet<string> Allowed = new HashSet<string>(), Obsolete = new HashSet<string>(); public List<Rule> Rules = new List<Rule>();
        public string Title { get { return Label.Length > 0 ? Label : Number.ToString(); } }                          // the name DCS shows: "1A", "TGP" or just the number
        public bool Allows(string clsid) { return Allowed.Contains(clsid); }
    }

    public class Aircraft
    {
        public string Id, Name, Picture = ""; public bool Helicopter, Flyable, Known = true;
        public List<KeyValuePair<int, string>> Missions = new List<KeyValuePair<int, string>>(); public List<Station> Stations = new List<Station>();       // stations as seen from the front, left to right
        public List<int[]> Covers = new List<int[]>();                         // numbers on the picture that mean something else
        public Station Station(int n) { foreach (Station s in Stations) if (s.Number == n) return s; return null; }
        public override string ToString() { return Name; }

        public void Sort()
        {
            bool marks = Stations.Exists(delegate(Station s) { return s.X >= 0; }), z = Stations.TrueForAll(delegate(Station s) { return s.Z.HasValue; });
            Stations.Sort(delegate(Station a, Station b)
            {
                int c = 0;
                if (marks) { if ((a.X >= 0) != (b.X >= 0)) return a.X >= 0 ? -1 : 1; if (a.X >= 0) c = a.X.CompareTo(b.X); if (c == 0 && a.X < 0) c = a.Number.CompareTo(b.Number); }
                else if (z) c = b.Z.Value.CompareTo(a.Z.Value);                // from the front the right wing is on the left
                return c != 0 ? c : b.Number.CompareTo(a.Number);
            });
        }

        // The station on the other side of the aircraft, or null for stations in the middle.
        public Station Opposite(Station s) { Station o = Other(s); return o != null && Other(o) == s ? o : null; }
        Station Other(Station s)
        {
            if (Stations.TrueForAll(delegate(Station q) { return q.Z.HasValue; }) && Stations.Exists(delegate(Station q) { return q.Z.Value != 0; }))
            {
                Station best = null; double d = 0.2; if (Math.Abs(s.Z.Value) < 0.05) return null;
                foreach (Station q in Stations) if (q != s && Math.Abs(q.Z.Value + s.Z.Value) + Math.Abs(q.Weapons.Count - s.Weapons.Count) * 0.001 < d) { best = q; d = Math.Abs(q.Z.Value + s.Z.Value) + Math.Abs(q.Weapons.Count - s.Weapons.Count) * 0.001; }
                return best;
            }
            List<Station> m = Stations.FindAll(delegate(Station q) { return q.X >= 0; });
            if (m.Count < 2) { int max = 0; foreach (Station q in Stations) max = Math.Max(max, q.Number); return max + 1 - s.Number == s.Number ? null : Station(max + 1 - s.Number); }
            if (s.X < 0) return null;
            double centre = 0; int hits = -1;                                  // the centre line is where most stations find a partner
            foreach (Station a in m) foreach (Station b in m) if (a.X < b.X)
            {
                double c = (a.X + b.X) / 2.0; int n = 0; foreach (Station p in m) if (Partner(m, p, c) != null) n++;
                if (n > hits || (n == hits && Math.Abs(c - 512) < Math.Abs(centre - 512))) { hits = n; centre = c; }
            }
            return Partner(m, s, centre);
        }
        static Station Partner(List<Station> l, Station s, double c)
        {
            Station best = null; double d = 14; if (Math.Abs(s.X - c) < 6) return null;
            foreach (Station q in l) { if (q == s) continue; double e = Math.Abs(q.X + s.X - 2 * c) + Math.Abs(q.Y - s.Y) * 0.5; if (e < d) { best = q; d = e; } }
            return best;
        }
    }

    public class Catalog
    {
        public readonly Dictionary<string, Weapon> Weapons = new Dictionary<string, Weapon>(StringComparer.Ordinal); public readonly Dictionary<string, Aircraft> Aircraft = new Dictionary<string, Aircraft>(StringComparer.Ordinal);
        public readonly List<WeaponInfo> Infos = new List<WeaponInfo>(); public string ExportVersion = "";         // DCS version of the export, "" = tables of the exe
        public static readonly string[] Categories = { "Air-to-ground missiles", "Guided bombs", "Guided rockets", "Bombs", "Cluster bombs", "Rockets", "Guns", "Air-to-air missiles", "Pods", "Fuel tanks", "Smoke and light", "Practice", "Other" };

        static string Resource(string name) { using (Stream s = typeof(Catalog).Assembly.GetManifestResourceStream(name)) using (StreamReader r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd(); }
        static double Num(string s) { double d; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0; }

        // exportFile: list written inside DCS, may be missing. A damaged one is ignored (reason in the log).
        public static Catalog Load(string exportFile)
        {
            Catalog c = new Catalog();
            foreach (string l in Resource("weapon_info.tsv").Split('\n'))
            {
                if (l.Length == 0 || l[0] == '#') continue; string[] f = l.TrimEnd('\r').Split('\t');
                WeaponInfo i = new WeaponInfo(); i.Rx = new Regex(f[0], RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); i.Category = f[1]; i.Effect = f[2]; i.Guidance = f[3]; i.Best = f[4]; i.Needs = f[5]; c.Infos.Add(i);
            }
            c.Read(Resource("aircraft.tsv"), false);
            if (exportFile != null && File.Exists(exportFile))
                try
                {
                    Catalog probe = new Catalog(); string text = File.ReadAllText(exportFile, Encoding.UTF8); probe.Read(text, true);
                    if (!text.TrimEnd().EndsWith("END") || probe.Aircraft.Count < 20) throw new Exception("the list is not complete");
                    c.Read(text, true); c.ExportVersion = probe.ExportVersion.Length > 0 ? probe.ExportVersion : "?";
                }
                catch (Exception e) { Log.Write("list from DCS ignored: " + e.Message); }
            foreach (string l in Resource("marks.tsv").Split('\n'))
            {
                if (l.Length == 0 || l[0] == '#') continue; string[] f = l.TrimEnd('\r').Split('\t'); Aircraft a; if (!c.Aircraft.TryGetValue(f[0], out a)) continue;
                int n = int.Parse(f[1]), x = int.Parse(f[2]), y = int.Parse(f[3]); if (n < 0) { a.Covers.Add(new int[] { x, y }); continue; } Station s = a.Station(n); if (s != null) { s.X = x; s.Y = y; }
            }
            foreach (Aircraft a in c.Aircraft.Values) a.Sort();
            return c;
        }

        void Read(string text, bool export)
        {
            List<Weapon> rows = new List<Weapon>(); Aircraft a = null;
            foreach (string line in text.Split('\n'))
            {
                string[] f = line.TrimEnd('\r').Split('\t');
                if (f[0] == "V") ExportVersion = f[1];
                else if (f[0] == "W")
                {
                    Weapon w; if (!Weapons.TryGetValue(f[1], out w)) { w = new Weapon(); w.Clsid = f[1]; w.Name = f[2].Length > 0 ? f[2] : f[1]; w.Info = InfoFor(w.Name, w.Clsid); Weapons[w.Clsid] = w; }       // known ones keep their English name
                    w.Kg = Num(f[3]); if (f[4].Length > 0) w.Picture = f[4]; rows.Add(w);
                }
                else if (f[0] == "A")
                {
                    Aircraft old; Aircraft.TryGetValue(f[1], out old); a = new Aircraft(); a.Id = f[1]; a.Name = old != null ? old.Name : f[2]; a.Helicopter = f[3] == "H"; a.Flyable = f[4] == "1";
                    a.Picture = old != null && old.Picture.Length > 0 ? old.Picture : f[6];
                    foreach (string m in f[7].Split(',')) { int i = m.IndexOf(':'); if (i > 0) a.Missions.Add(new KeyValuePair<int, string>(int.Parse(m.Substring(0, i)), m.Substring(i + 1))); }
                    if (old != null && old.Missions.Count == a.Missions.Count) { Dictionary<int, string> en = new Dictionary<int, string>(); foreach (KeyValuePair<int, string> m in old.Missions) en[m.Key] = m.Value; for (int i = 0; i < a.Missions.Count; i++) { string n; if (en.TryGetValue(a.Missions[i].Key, out n)) a.Missions[i] = new KeyValuePair<int, string>(a.Missions[i].Key, n); } }
                    Aircraft[a.Id] = a;
                }
                else if (f[0] == "P")
                {
                    if (a == null || a.Id != f[1]) a = Aircraft[f[1]]; Station s = new Station(); s.Number = int.Parse(f[2]); s.Label = f[3].TrimStart('@'); if (f[5].Length > 0) s.Z = Num(f[5]);
                    foreach (string n in f[7].Split(',')) if (n.Length > 0) { bool obs = n.EndsWith("-"); Weapon w = rows[int.Parse(obs ? n.Substring(0, n.Length - 1) : n)]; if (!s.Allowed.Add(w.Clsid)) continue; s.Weapons.Add(w); if (obs) s.Obsolete.Add(w.Clsid); }
                    a.Stations.Add(s);
                }
                else if (f[0] == "R")
                {
                    Station s = Aircraft[f[1]].Station(int.Parse(f[2])); Rule r = new Rule(); r.Weapon = rows[int.Parse(f[3])]; r.Required = f[4] == "R"; r.Other = int.Parse(f[5]);
                    if (f[6] == "*") r.Any = true; else r.Clsids.AddRange(f[6].Split('|')); s.Rules.Add(r);
                }
            }
        }

        public WeaponInfo InfoFor(string name, string clsid) { string t = name + " [" + clsid + "]"; foreach (WeaponInfo i in Infos) if (i.Rx.IsMatch(t)) return i; return new WeaponInfo(); }

        public Weapon Find(string clsid)
        {
            Weapon w; if (Weapons.TryGetValue(clsid, out w)) return w;
            w = new Weapon(); w.Clsid = clsid; w.Name = clsid; w.Known = false; w.Info = InfoFor(clsid, clsid); Weapons[clsid] = w; return w;
        }

        // An aircraft that is only known from preset files (a mod, or newer than the tables): stations and weapons as far as its presets use them.
        public Aircraft FromPresets(string id, IEnumerable<Preset> presets)
        {
            Aircraft a = new Aircraft(); a.Id = a.Name = id; a.Known = false; a.Flyable = true;
            foreach (Preset p in presets) foreach (KeyValuePair<int, Mount> m in p.Mounts)
            {
                Station s = a.Station(m.Key); if (s == null) { s = new Station(); s.Number = m.Key; a.Stations.Add(s); }
                if (s.Allowed.Add(m.Value.Clsid)) s.Weapons.Add(Find(m.Value.Clsid));
            }
            a.Sort(); Aircraft[id] = a; return a;
        }

        static readonly Regex Side = new Regex(@"left|right|port|starboard|(?<![A-Za-z])[LR](?![A-Za-z])|\*[\\/|-]\*", RegexOptions.IgnoreCase);
        // The same weapon for the opposite station: some have a left and a right version.
        public Weapon Mirror(Weapon w, Station to, bool any)
        {
            if (Side.IsMatch(w.Name)) { string n = Side.Replace(w.Name, "#"); foreach (Weapon q in to.Weapons) if (q != w && Side.IsMatch(q.Name) && Side.Replace(q.Name, "#") == n && Math.Abs(q.Kg - w.Kg) < 1) return q; }
            if (to.Allows(w.Clsid)) return w;
            foreach (Weapon q in to.Weapons) if (q.Name == w.Name && Math.Abs(q.Kg - w.Kg) < 1) return q;                // the same name with another id
            return any ? w : null;
        }
    }
}
