-- SCFlight: live Star Citizen control display for the RadioMaster TX15 / TX15 MAX.
-- Reads the outputs of the "Star Citizen" model. It only displays; it controls nothing.
-- The instruments show your stick inputs, not the ship's real attitude or speed.
-- Names, colors and sections come from layout.lua beside this file, which the Radio HUD app writes.
-- If that file is missing or broken, the standard set below is used.

local color = {
  back  = lcd.RGB(18, 21, 28),    card  = lcd.RGB(29, 34, 44),    track = lcd.RGB(48, 55, 69),
  text  = lcd.RGB(226, 231, 239), soft  = lcd.RGB(142, 152, 170), dark  = lcd.RGB(12, 18, 28),
  blue  = lcd.RGB(64, 176, 240),  amber = lcd.RGB(232, 188, 110),
  violet = lcd.RGB(172, 148, 250),
  coral = lcd.RGB(240, 132, 122), green = lcd.RGB(126, 200, 160),
}

local shades = {
  white = color.text, grey = color.soft, coral = color.coral, red = lcd.RGB(244, 104, 100),
  orange = lcd.RGB(244, 160, 84), amber = color.amber, green = color.green, lime = lcd.RGB(112, 212, 124),
  teal = lcd.RGB(72, 204, 204), blue = color.blue, royal = lcd.RGB(104, 160, 255),
  violet = color.violet, pink = lcd.RGB(240, 120, 190),
}
local show = { top = true, mid = true, act = true, but = true }

-- What each control does, unless layout.lua says otherwise
local modes = {
  { src = "sa", tag = "SA  Throttle", "Forward", "Fwd / Rev", "Reverse",
    tint = { color.green, color.amber, color.coral } },
  { src = "sb", tag = "SB  Mode", "SCM", "Power", "NAV",
    tint = { color.blue, color.amber, color.violet } },
  { src = "sc", tag = "SC  Stick", "Flight", "Hover", "Precise",
    tint = { color.green, color.amber, color.amber } },
  { src = "sd", tag = "SD  Gear", "Up", "Views", "Down",
    tint = { color.text, color.blue, color.blue } },
}
local accent = color.blue   -- set on every refresh from the SB mode
local actions = {
  { src = "se",   tag = "SE",      name = "Boost", tint = color.coral },
  { src = "sf",   tag = "SF",      name = "Fire / QT" },
  { src = "ch17", tag = "R up",    name = "Decoy" },
  { src = "ch18", tag = "R down",  name = "Noise" },
  { src = "ch19", tag = "R left",  name = "Target" },
  { src = "ch20", tag = "R right", name = "Hostile" },
}
-- Buttons 1 to 6 are read from the channels the PC receives, because widgets cannot
-- read them by name. Each tint matches the light on the real button.
local buttons = {
  { src = "ch11", tag = "1", name = "Brake",    tint = lcd.RGB(244, 104, 100) },
  { src = "ch12", tag = "2", name = "Decouple", tint = lcd.RGB(244, 160, 84) },
  { src = "ch13", tag = "3", name = "Missile",  tint = lcd.RGB(240, 120, 190) },
  { src = "ch14", tag = "4", name = "Mode",     tint = lcd.RGB(104, 160, 255) },
  { src = "ch15", tag = "5", name = "ATC",      tint = lcd.RGB(72, 204, 204) },
  { src = "ch16", tag = "6", name = "Ready",    tint = lcd.RGB(112, 212, 124) },
}
-- With SB in the middle, buttons 1 to 6 move ship power instead. Tap for one step, hold for
-- the maximum or minimum. The game decides the real levels; the radio cannot see them.
local power = {
  { src = "ch23", tag = "1 Weapons", name = "Less", tint = color.coral, low = true },
  { src = "ch23", tag = "2 Weapons", name = "More", tint = color.coral },
  { src = "ch24", tag = "3 Engines", name = "Less", tint = color.green, low = true },
  { src = "ch24", tag = "4 Engines", name = "More", tint = color.green },
  { src = "ch25", tag = "5 Shields", name = "Less", tint = color.blue, low = true },
  { src = "ch25", tag = "6 Shields", name = "More", tint = color.blue },
}
-- With SD in the middle, buttons 1 to 3 pick a camera view instead. Reset and the views share
-- one channel, so each tile lights only at its own level (`at`).
local views = {
  { src = "ch26", at = -512, tag = "1 View", name = "In / out", tint = color.blue },
  { src = "ch26", at = 512,  tag = "2 View", name = "Saved 1",  tint = color.violet },
  { src = "ch26", at = 1024, tag = "3 View", name = "Saved 2",  tint = shades.teal },
}
local reset = { src = "ch26", at = -1024, tag = "R right", name = "Reset", tint = color.amber }

-- layout.lua returns lists of words: { "act1", "SE", "Boost", "coral" }
local function customize()
  local chunk = loadScript("/WIDGETS/SCFlight/layout.lua", "tx")
  if not chunk then return end
  local ok, rows = pcall(chunk)
  if not ok or type(rows) ~= "table" then return end
  local where = { sa = modes[1], sb = modes[2], sc = modes[3], sd = modes[4], reset1 = reset }
  for i = 1, 6 do
    where["act" .. i], where["but" .. i], where["pow" .. i] = actions[i], buttons[i], power[i]
  end
  for i = 1, 3 do where["view" .. i] = views[i] end
  for _, row in ipairs(rows) do
    if type(row) == "table" then
      local t = where[row[1]]
      if row[1] == "show" then
        local s, any = {}, false
        for i = 2, #row do
          if show[row[i]] ~= nil then s[row[i]] = true; any = true end
        end
        if any then for k in pairs(show) do show[k] = s[k] or false end end
      elseif t and t.tint and type(t.tint) == "table" then
        t.tag = row[2] or t.tag
        for i = 1, 3 do
          t[i] = row[1 + i * 2] or t[i]
          t.tint[i] = shades[row[2 + i * 2]] or t.tint[i]
        end
      elseif t then
        t.tag, t.name = row[2] or t.tag, row[3] or t.name
        if row[4] == "" then t.tint = nil else t.tint = shades[row[4]] or t.tint end
      end
    end
  end
end
customize()

local GLOW = 30   -- hundredths of a second a tile stays lit after a quick tap

local floor = math.floor
local fonts = { DBLSIZE, MIDSIZE, 0, SMLSIZE }

local function value(source)
  local v = getValue(source)
  return type(v) == "number" and v or 0
end

-- Says the SB mode once the switch has rested, so passing through the middle stays quiet.
-- Nothing is said when the radio starts.
local SOUNDS = "/WIDGETS/SCFlight/snd/"
local SETTLE = 30   -- hundredths of a second
local words = { "combat", "power", "quantum" }
local spoken, resting, since

local function announce()
  local v, now = value("sb"), getTime()
  local p = v < -300 and 1 or v > 300 and 3 or 2
  if p ~= resting then resting, since = p, now end
  if p == spoken or now - since < SETTLE then return end
  if spoken then playFile(SOUNDS .. words[p] .. ".wav") end
  spoken = p
end

local function rect(x, y, width, height, c)
  lcd.drawFilledRectangle(floor(x), floor(y), floor(width), floor(height), c)
end

-- Rounded box
local function card(x, y, width, height, c, r)
  x, y, width, height = floor(x), floor(y), floor(width), floor(height)
  rect(x + r, y, width - 2 * r, height, c)
  rect(x, y + r, width, height - 2 * r, c)
  local right, bottom = x + width - r - 1, y + height - r - 1
  lcd.drawFilledCircle(x + r, y + r, r, c)
  lcd.drawFilledCircle(right, y + r, r, c)
  lcd.drawFilledCircle(x + r, bottom, r, c)
  lcd.drawFilledCircle(right, bottom, r, c)
end

-- Largest font, from `size` down, that fits the box
local function text(x, y, width, height, str, c, size, align)
  local font, tw, th
  for i = size, #fonts do
    font = fonts[i]
    tw, th = lcd.sizeText(str, font)
    if tw <= width and th <= height then break end
  end
  if align == "right" then x = x + width - tw elseif align ~= "left" then x = x + (width - tw) / 2 end
  lcd.drawText(floor(x), floor(y + (height - th) / 2), str, font + c)
end

local function mode(x, y, width, height, m)
  local v = value(m.src)
  local p = v < -300 and 1 or v > 300 and 3 or 2
  card(x, y, width, height, color.card, 8)
  text(x + 8, y + 3, width - 24, height * 0.36, m.tag, color.soft, 4, "left")
  text(x + 8, y + height * 0.38, width - 24, height * 0.58, m[p], m.tint[p], 2, "left")
  local seg = floor((height - 20) / 3)   -- three marks show where the switch sits
  for i = 1, 3 do
    rect(x + width - 11, y + 8 + (i - 1) * (seg + 2), 4, seg, i == p and m.tint[p] or color.track)
  end
end

local function tile(x, y, width, height, t, strip)
  local now = getTime()
  local v = value(t.src)
  if t.low then v = -v end   -- "Less" buttons pull their channel down
  local hit = v > 0
  if t.at then hit = math.abs(v - t.at) < 256 end
  if hit then t.lit = now end
  local on = t.lit ~= nil and now - t.lit <= GLOW
  card(x, y, width, height, on and (t.tint or accent) or color.card, 6)
  if strip and not on then rect(x + 10, y + height - 5, width - 20, 3, t.tint) end
  text(x + 3, y + 2, width - 6, height * 0.42, t.tag, on and color.dark or color.soft, 4)
  text(x + 3, y + height * 0.40, width - 6, height * 0.48, t.name, on and color.dark or color.text, 3)
end

-- Input from -1 to 1
local function input(source)
  return math.max(-1, math.min(1, value(source) / 1024))
end

local function percent(v)
  return floor(math.abs(v) * 100 + 0.5)
end

-- Slim bar that grows from its middle; upright when taller than wide
local function slim(x, y, width, height, v, c)
  rect(x, y, width, height, color.track)
  if height > width then
    local mid, len = floor(y + height / 2), floor(math.abs(v) * height / 2)
    if len > 0 then rect(x, v > 0 and mid - len or mid, width, len, c) end
    rect(x - 3, mid, width + 6, 1, color.soft)
  else
    local mid, len = floor(x + width / 2), floor(math.abs(v) * width / 2)
    if len > 0 then rect(v < 0 and mid - len or mid, y, len, height, c) end
    rect(mid, y - 3, 1, height + 6, color.soft)
  end
end

-- Move: forward and strafe on a pad, up and down on the bar beside it
local function movePanel(x, y, width, height)
  card(x, y, width, height, color.card, 8)
  text(x + 10, y + 4, 60, 18, "Move", color.soft, 4, "left")
  text(x + width - 74, y + 4, 64, 18, "Up / down", color.soft, 4, "right")
  local size = floor(math.min(height - 34, width - 52))
  local px, py = floor(x + 12), floor(y + 26 + (height - 34 - size) / 2)
  local mid, travel = floor(size / 2), floor(size / 2) - 9
  card(px, py, size, size, color.back, 8)
  rect(px + mid, py + 6, 1, size - 12, color.track)
  rect(px + 6, py + mid, size - 12, 1, color.track)
  local dx, dy = floor(input("ch4") * travel + 0.5), floor(input("ch3") * travel + 0.5)
  local cx, cy = px + mid, py + mid
  if dx ~= 0 or dy ~= 0 then   -- line from the center, so the direction stands out
    for i = 0, 1 do lcd.drawLine(cx + i, cy, cx + dx + i, cy - dy, SOLID, accent) end
  end
  lcd.drawFilledCircle(cx + dx, cy - dy, 7, accent)
  slim(x + width - 26, py, 10, size, input("ch5"), accent)
end

-- Turn: wings bank with roll and rise with pitch; yaw is the bar underneath
local function turnPanel(x, y, width, height)
  card(x, y, width, height, color.card, 8)
  text(x + 10, y + 4, width - 20, 18, "Turn", color.soft, 4, "left")
  local radius = floor(math.min(height - 46, width - 24) / 2)
  local cx, cy = floor(x + width / 2), floor(y + 20 + radius + (height - 46 - radius * 2) / 2)
  lcd.drawFilledCircle(cx, cy, radius, color.track)
  lcd.drawFilledCircle(cx, cy, radius - 2, color.back)
  rect(cx - radius + 4, cy, 8, 1, color.soft)
  rect(cx + radius - 11, cy, 8, 1, color.soft)
  rect(cx, cy - radius + 4, 1, 6, color.soft)

  local angle = input("ch1") * math.pi / 3
  local wy = cy - input("ch2") * (radius - 16)
  local reach = math.sqrt((radius - 5) ^ 2 - (wy - cy) ^ 2) * 0.86
  local c, s = math.cos(angle), math.sin(angle)
  local function px(d) return floor(cx + c * d + 0.5) end
  local function py(d) return floor(wy + s * d + 0.5) end
  for i = -1, 1 do
    lcd.drawLine(px(-reach), py(-reach) + i, px(-9), py(-9) + i, SOLID, color.amber)
    lcd.drawLine(px(9), py(9) + i, px(reach), py(reach) + i, SOLID, color.amber)
  end
  lcd.drawFilledCircle(cx, floor(wy + 0.5), 4, color.amber)

  text(x + 10, y + height - 19, 26, 16, "Yaw", color.soft, 4, "left")
  slim(x + 42, y + height - 14, width - 54, 7, input("ch6"), color.amber)
end

-- Thrust: a big number and direction, with the two knobs below
local function thrustPanel(x, y, width, height)
  card(x, y, width, height, color.card, 8)
  local v = input("ch3")
  local n = percent(v)
  local label = n == 0 and "Thrust idle" or v > 0 and "Forward" or "Reverse"
  local c = n == 0 and color.soft or v > 0 and color.green or color.coral
  text(x + 10, y + 4, width - 20, 18, label, n == 0 and color.soft or c, 4, "left")
  text(x + 8, y + 22, width - 16, height * 0.36, n .. "%", c, 1)
  for i, k in ipairs({ { "S1", "ch7" }, { "S2", "ch8" } }) do
    local ky = y + height - 46 + (i - 1) * 20
    local bw = floor(width - 44)
    text(x + 10, ky, 20, 16, k[1], color.soft, 4, "left")
    rect(x + 34, ky + 5, bw, 7, color.track)
    local len = floor(bw * (input(k[2]) + 1) / 2)
    if len > 0 then rect(x + 34, ky + 5, len, 7, accent) end
  end
end

local function refresh(w, event)
  announce()
  local full = event ~= nil
  local width, height = full and LCD_W or w.zone.w, full and LCD_H or w.zone.h
  rect(0, 0, width, height, color.back)
  accent = value("sb") > 300 and modes[2].tint[3] or modes[2].tint[1]
  local g = 6

  if width < 380 or height < 200 then   -- small zone: just the four modes, two by two
    local mw, mh = floor((width - g * 3) / 2), floor((height - g * 3) / 2)
    for i, m in ipairs(modes) do
      mode(g + (i - 1) % 2 * (mw + g), g + floor((i - 1) / 2) * (mh + g), mw, mh, m)
    end
    return
  end

  -- The sticks take the space that is left; without them, the other rows grow to fill the screen
  local modeH, tileH = floor(height * 0.17), floor(height * 0.155)
  local rows = (show.top and 1 or 0) + (show.mid and 1 or 0) + (show.act and 1 or 0) + (show.but and 1 or 0)
  local free = height - g * (rows + 1)
  local fixed = (show.top and modeH or 0) + (show.act and tileH or 0) + (show.but and tileH or 0)
  if not show.mid then modeH, tileH = floor(modeH * free / fixed), floor(tileH * free / fixed) end
  local y = g

  if show.top then
    local modeW = floor((width - g * 5) / 4)
    for i, m in ipairs(modes) do mode(g + (i - 1) * (modeW + g), y, modeW, modeH, m) end
    y = y + modeH + g
  end
  if show.mid then
    local mid = free - fixed
    local side = floor((width - g * 4) * 0.36)
    movePanel(g, y, side, mid)
    turnPanel(g * 2 + side, y, side, mid)
    thrustPanel(g * 3 + side * 2, y, width - g * 4 - side * 2, mid)
    y = y + mid + g
  end
  local tileW = floor((width - g * 7) / 6)
  local sb = value("sb")
  local powering = sb > -300 and sb < 300
  local sd = value("sd")
  local viewing = sd > -300 and sd < 300
  for i = 1, 6 do
    local x, ty = g + (i - 1) * (tileW + g), y
    if show.act then
      tile(x, ty, tileW, tileH, powering and i == 6 and reset or actions[i])
      ty = ty + tileH + g
    end
    if show.but then
      tile(x, ty, tileW, tileH, viewing and views[i] or powering and power[i] or buttons[i], true)
    end
  end
end

return {
  name = "SCFlight",
  options = {},
  create = function(zone, options) return { zone = zone, options = options } end,
  update = function(w, options) w.options = options end,
  refresh = refresh,
  background = announce,
}
