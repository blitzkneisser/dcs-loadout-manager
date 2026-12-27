-- DCS Loadout Manager: writes the list of aircraft, stations and weapons of this DCS installation once, then deletes itself.
-- Put into Saved Games\DCS\Scripts\Hooks by the app after a question. It only reads; safe to delete.
-- Result: Saved Games\DCS\LoadoutManager\dcs_export.tsv (rows: see tools\make_data.py), or export_error.txt with the reason.
pcall(function()
  local lfs = require('lfs')
  local ROOT = lfs.writedir()
  local DIR, HOOK = ROOT .. 'LoadoutManager\\', ROOT .. 'Scripts\\Hooks\\LoadoutManagerExport.lua'
  local done = false

  local function txt(s) if type(s) ~= 'string' and type(s) ~= 'number' then return '' end return (tostring(s):gsub('[%c]', ' ')) end
  local function num(x) x = tonumber(x) if not x or x ~= x or x == math.huge or x == -math.huge then return '' end return string.format('%.6g', x) end
  local function base(p) return (txt(p):gsub('\\', '/'):gsub('^.*/', '')) end

  local function find_db()
    if type(db) == 'table' and db.Units then return db end
    if type(_G.db) == 'table' and _G.db.Units then return _G.db end
    local ok, b = pcall(require, '_G') if ok and type(b) == 'table' and type(b.db) == 'table' and b.db.Units then return b.db end
    local ok2, api = pcall(require, 'me_db_api') if ok2 and type(api) == 'table' and type(api.db) == 'table' and api.db.Units then return api.db end
    return nil
  end

  local function build(d)
    local out, row, count = {}, {}, 0
    local launch = {}
    for _, cat in pairs(d.Weapons.Categories) do for _, l in pairs(cat.Launchers or {}) do if l.CLSID then launch[l.CLSID] = l end end end
    local function add(...) out[#out + 1] = table.concat({...}, '\t') end
    local function weapon(c)
      if row[c] then return row[c] end
      local l = launch[c] or {}
      add('W', txt(c), txt(l.displayName or l.DisplayName or l.name or l.Name), num(l.Weight), base(l.Picture))
      row[c] = count; count = count + 1
      return row[c]
    end
    add('V', txt(_G._APP_VERSION or __DCS_VERSION__ or ''), os.date('%Y-%m-%d'))
    local function rules(id, n, r, kind, list)
      if type(list) ~= 'table' then return end
      for _, q in pairs(list) do
        if type(q) == 'table' and q.station then
          local l = {}
          if type(q.loadout) == 'table' then for _, c in ipairs(q.loadout) do l[#l + 1] = txt(c) end end
          local text = '*' if type(q.loadout) == 'table' and #l > 0 then text = table.concat(l, '|') end
          add('R', id, n, r, kind, num(q.station), text)
        end
      end
    end
    local function units(list, kind)
      for _, u in pairs(list) do
        local id = txt(u.swapped_names and u.type or (u.type or u.Name))
        if type(u.Pylons) == 'table' and next(u.Pylons) and id ~= '' then
          local st, extra = {}, {}
          for _, p in pairs(u.Pylons) do
            if type(p) == 'table' and tonumber(p.Number) then
              local w = {}
              for _, l in ipairs(p.Launchers or {}) do
                if type(l) == 'table' and type(l.CLSID) == 'string' and l.CLSID ~= '' then
                  local r = weapon(l.CLSID)
                  w[#w + 1] = r .. (l.obsolete and '-' or '')
                  extra[#extra + 1] = {num(p.Number), r, l}
                end
              end
              st[#st + 1] = {'P', id, num(p.Number), txt(p.DisplayName), num(p.Order or p.Number), num(p.Z), num(p.Y), table.concat(w, ',')}
            end
          end
          local m = {}
          for _, t in pairs(u.Tasks or {}) do if type(t) == 'table' and tonumber(t.WorldID) then m[#m + 1] = num(t.WorldID) .. ':' .. (txt(t.Name):gsub('[,:]', ' ')) end end
          add('A', id, txt(u.DisplayName or u.Name), kind, u.HumanCockpit and '1' or '0', num(u.wing_span or u.rotor_diameter), base(u.Picture), table.concat(m, ','))
          for _, s in ipairs(st) do add(unpack(s)) end
          for _, x in ipairs(extra) do rules(id, x[1], x[2], 'R', x[3].required); rules(id, x[1], x[2], 'F', x[3].forbidden) end
        end
      end
    end
    units(d.Units.Planes.Plane, 'P'); units(d.Units.Helicopters.Helicopter, 'H')
    add('END')
    return table.concat(out, '\n') .. '\n'
  end

  local function write(name, text) lfs.mkdir(ROOT .. 'LoadoutManager') local f = io.open(DIR .. name, 'wb') if f then f:write(text) f:close() return true end return false end

  local function try(last)
    if done then return end
    local d = find_db()
    if not d then if last then done = true write('export_error.txt', 'The unit list of DCS was not found.\n') os.remove(HOOK) end return end
    done = true
    local ok, res = pcall(build, d)
    if ok then
      if write('dcs_export.new', res) then os.remove(DIR .. 'dcs_export.tsv') os.rename(DIR .. 'dcs_export.new', DIR .. 'dcs_export.tsv') os.remove(DIR .. 'export_error.txt') end
    else write('export_error.txt', tostring(res) .. '\n') end
    os.remove(HOOK)
  end

  try(false)
  if not done and DCS and DCS.setUserCallbacks then
    DCS.setUserCallbacks({onShowMainInterface = function() pcall(try, false) end, onMissionLoadEnd = function() pcall(try, false) end, onSimulationStart = function() pcall(try, true) end})
  end
end)
