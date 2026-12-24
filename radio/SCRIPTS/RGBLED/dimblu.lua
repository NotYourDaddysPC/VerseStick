-- dimblu: gimbal lights for the Star Citizen model. One steady color, or one per SB position.

-- Red, green, blue: 0 to 255. Lower numbers are dimmer.
local BLUE = { 0, 5, 18 }

-- true: the lights follow SB and use these colors for up, middle and down
local BY_MODE = false
local MODES = { { 0, 9, 18 }, { 18, 10, 0 }, { 8, 0, 18 } }

local LEDS = BLING_LED_STRIP_LENGTH or 20   -- gimbal rings only, not the buttons
local nextRefresh, shown, sb = 0, nil, nil

local function pick()
  if not BY_MODE then return BLUE end
  if not sb then
    local info = getFieldInfo("sb")
    sb = info and info.id
    if not sb then return BLUE end
  end
  local v = getSourceValue(sb)
  if type(v) ~= "number" then return BLUE end
  return MODES[v < -300 and 1 or v > 300 and 3 or 2]
end

local function run()
  local now, c = getTime(), pick()
  if c == shown and now < nextRefresh then return end
  shown, nextRefresh = c, now + 100   -- a new color at once, the same one once a second
  for i = 0, LEDS - 1 do setRGBLedColor(i, c[1], c[2], c[3]) end
  applyRGBLedColors()
end

local function init() nextRefresh, shown = 0, nil end
local function background() end

return { init = init, run = run, background = background }
