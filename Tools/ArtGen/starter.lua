-- Makes an Aseprite source from a strip of frames: the old art on a hidden "Reference" layer, "Art" on top.
-- Run by generate_art.py --starter.
local p = app.params
app.open(p.strip)
app.command.ImportSpriteSheet{ ui = false, type = SpriteSheetType.HORIZONTAL,
  frameBounds = Rectangle(0, 0, tonumber(p.w), tonumber(p.h)) }
local spr = app.activeSprite
spr.layers[1].name = "Reference"
spr.layers[1].isVisible = false
spr:newLayer().name = "Art"
spr:setPalette(Palette{ fromFile = p.palette })
spr:saveAs(p.out)
