"""Runs data\\export_hook.lua in Lua 5.1 against a small stand-in for the unit database of DCS (needs lupa). Not a replacement for a run inside DCS.
   python tests\\test_hook.py"""
import os, shutil
from lupa.lua51 import LuaRuntime

here = os.path.dirname(os.path.abspath(__file__)); work = os.path.join(here, "work", "hook"); shutil.rmtree(work, ignore_errors=True); os.makedirs(os.path.join(work, "Scripts", "Hooks"))
src = open(os.path.join(here, "..", "data", "export_hook.lua"), encoding="utf-8").read(); hook = os.path.join(work, "Scripts", "Hooks", "LoadoutManagerExport.lua")
DB = """{ Weapons = { Categories = { { Name = 'B', Launchers = { { CLSID = '{A}', displayName = 'Bomb\\tA', Weight = 241, Picture = 'x/y/a.png' }, { CLSID = '{B}', displayName = 'B' } } } } },
 Units = { Planes = { Plane = { { type = 'P-1', Name = 'Plane One', DisplayName = 'Plane One', swapped_names = true, HumanCockpit = true, wing_span = 10.5, Picture = 'P.png', Tasks = { { WorldID = 31, Name = 'CAS' } },
   Pylons = { { Number = 1, DisplayName = '1A', X = 0, Y = -0.5, Z = -3.25, Launchers = { { CLSID = '{A}', required = { { station = 2, loadout = { '{B}' } } } }, { CLSID = '{B}', obsolete = true, forbidden = { { station = 2 } } } } }, { Number = 2, Z = 3.25, Launchers = { { CLSID = '{A}' } } } } }, { Name = 'NoPylons' } } },
   Helicopters = { Helicopter = {} } } }"""
fails = 0
def check(what, ok):
    global fails; print(("PASS  " if ok else "FAIL  ") + what); fails += not ok
def run(setup):
    for f in ("dcs_export.tsv", "export_error.txt"):
        p = os.path.join(work, "LoadoutManager", f); os.path.exists(p) and os.remove(p)
    open(hook, "w", encoding="utf-8").write(src); lua = LuaRuntime(unpack_returned_tuples=True); g = lua.globals()
    g.ROOT = work + "\\"; g.mk = lambda p: os.makedirs(p, exist_ok=True)
    lua.execute("package.preload.lfs = function() return { writedir = function() return ROOT end, mkdir = function(p) mk(p) end } end\nCB = nil DCS = { setUserCallbacks = function(t) CB = t end }\n" + setup); lua.execute(src); return lua
def result(f="dcs_export.tsv"):
    p = os.path.join(work, "LoadoutManager", f); return open(p, encoding="utf-8").read() if os.path.exists(p) else None

run("db = " + DB); t = result()
want = ["W\t{A}\tBomb A\t241\ta.png", "W\t{B}\tB\t\t", "A\tP-1\tPlane One\tP\t1\t10.5\tP.png\t31:CAS", "P\tP-1\t1\t1A\t1\t-3.25\t-0.5\t0,1-", "P\tP-1\t2\t\t2\t3.25\t\t0", "R\tP-1\t1\t0\tR\t2\t{B}", "R\tP-1\t1\t1\tF\t2\t*", "END"]
check("list is written", t is not None and t.split("\n")[1:-1] == want); 
if t and t.split("\n")[1:-1] != want: print(t)
check("script deletes itself", not os.path.exists(hook))
lua = run(""); check("no database yet: waits", result() is None and os.path.exists(hook)); lua.execute("db = " + DB + " CB.onShowMainInterface()"); check("second try works", result() is not None and not os.path.exists(hook))
lua = run(""); lua.execute("CB.onSimulationStart()"); check("never found: reason is written, script gone", result("export_error.txt") is not None and not os.path.exists(hook))
run("db = { Units = { Planes = { Plane = {} } } }"); check("damaged database: reason is written", result() is None and result("export_error.txt") is not None and not os.path.exists(hook))
print("all passed" if not fails else "%d FAILED" % fails); raise SystemExit(bool(fails))
