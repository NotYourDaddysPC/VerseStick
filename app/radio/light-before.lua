-- dimblu: steady dim blue gimbal lights, the same blue vbatt shows with no battery reading.

-- Red, green, blue: 0 to 255. Lower numbers are dimmer.
local BLUE = { 0, 5, 18 }

local LEDS = BLING_LED_STRIP_LENGTH or 20   -- gimbal rings only, not the buttons
local nextRefresh = 0

local function run()
  local now = getTime()
  if now < nextRefresh then return end
  nextRefresh = now + 100   -- once a second is plenty for a steady color
  for i = 0, LEDS - 1 do setRGBLedColor(i, BLUE[1], BLUE[2], BLUE[3]) end
  applyRGBLedColors()
end

local function init() nextRefresh = 0 end
local function background() end

return { init = init, run = run, background = background }
