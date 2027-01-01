# Replacing Rei and Nina’s portraits and rooms

This guide covers the F9 officer screens in the upcoming client. If your installation lacks `UnitedFront/icons/`, install a build with the officer screens first.

## Choose what to replace

To change a room, export one PNG. To redraw an officer, make a full portrait and the matching face patches from the same layered illustration. The client reuses those patches when the officer speaks or blinks.

Work in `Client/UnitedFront/icons/` in the source tree. For a local test, copy the finished PNGs to `UnitedFront/icons/` beside the game executable. Keep a backup outside the mod folder. Use the exact lowercase filenames below.

| Officer | Transparent portrait | Opaque background | Face crop in portrait pixels |
| --- | --- | --- | --- |
| Rei, mission intelligence | `rei.png` · 740 × 1530 | `intelligence.png` · 1024 × 1536 | x 268, y 192, width 220, height 182 |
| Nina, logistics | `nina.png` · 768 × 1254 | `procurement.png` · 1024 × 1536 | x 270, y 210, width 220, height 182 |

All coordinates start at the upper-left corner. The sizes above match the supplied artwork.

## Paint the room

1. Use a 1024 × 1536 canvas. Give Rei an intelligence center with maps and consoles, or Nina a procurement office with order files and storage shelves.
2. Keep the character on a separate layer. Preview the room behind her and put recognizable details near the sides of her silhouette. The game centers and crops the room to fill a 452 × 670 panel.
3. Hide the character and all guides. Export the room without dialogue, labels or buttons. The client draws the interface.

## Draw and animate the officer

1. Create a transparent RGBA canvas at the portrait size above. Place the existing portrait on a temporary guide layer. Match the eye and mouth positions, leaving both arms inside the canvas. Keep the body, hair and lighting fixed across expressions.
2. Draw the replacement character with open eyes and a speaking mouth. Hide the guide and room, then export the entire canvas as `rei.png` or `nina.png`. The game fits the portrait proportionally and anchors it at the bottom center.
3. Save the face selection from the table. For each expression, change only the relevant facial features and export the same **220 × 182** selection at 1:1 scale. Include the underlying face colors. Disable automatic trimming and resizing.

| Officer | Face PNG | What to draw |
| --- | --- | --- |
| Rei | `rei_calm_rest.png` | Relaxed, closed mouth |
| Rei | `rei_rest.png` | Serious, closed mouth for urgent briefings |
| Rei | `rei_blink.png` | Closed eyelids aligned with the open eyes |
| Nina | nina_tired.png | Tired expression |
| Nina | `nina_rest.png`, `nina_blink.png` | Neutral resting face and closed-eye face |
| Nina | `nina_worried.png`, `nina_worried_rest.png`, `nina_worried_blink.png` | Worried speaking, resting and blinking faces |

Rei’s client builds intermediate frames from the portrait and three patches. Within the face crop, the eye rectangle starts at (4, 33) and measures 212 × 68. The mouth rectangle starts at (89, 130) and measures 68 × 52. Keep the eyes near (52, 65) and (172, 57), and the mouth near (123, 160). For Reaver warnings, the client raises the inner brows on all three eyelid frames and uses the urgent mouth. Check the brow movement on the open and closed eyes when changing the portrait. The current renderer skips `rei_calm.png` and `rei_calm_blink.png`.

During a voting rush, the client uses the optional static face patch **nina_tired.png**. It scales the image to 220 × 182 at load time and skips the talking and blinking layers until voting slows down. The supplied patch was generated from Nina’s resting face. If the file is absent, Nina keeps her normal expressions.

Nina uses the whole patch at rest. During a speaking blink, the game draws only the top 99 pixels of the blink patch. Keep that seam clear of the mouth.

For a different pose, update the anchors and masks in `Client/UnitedFront/Atlas.gd` before exporting. Rei uses `REI_FACE`, `REI_EYES`, `REI_LIPS` and the centers in `prepare_rei()`. Nina uses `face_origin` in `draw_portrait()`. Keeping the supplied alignment lets you change the art with PNGs alone.

## Check the result

Restart the game after replacing the files. Open F9 and check both officers at a small window size and at full screen.

- Select routine and urgent missions with Rei. Watch the mouth settle and wait for a blink.
- Check Nina during normal and low stock. Look for a visible rectangle across the cheeks, moving hair or doubled eyes. If you see one, compare the patch against the original selection at full size.
- Check the shoulders, elbows and background edges. If a room looks empty, confirm the filename and that the PNG opens correctly.

For a GitHub contribution, include only the replacement PNGs and any required alignment changes. Credit the artist and identify the permission or license for redistribution. Remove personal metadata from exports.
