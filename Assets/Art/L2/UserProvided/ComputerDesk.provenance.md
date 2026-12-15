# Computer desk import

Source: user-supplied furniture contact sheet, codex-clipboard-f117001d-ea84-4623-ac4d-dd54e059b28a.jpg.

Transparent asset derived with the built-in image_gen image editing tool. Original generated output is retained under the Codex generated_images directory. Unity imports a trimmed sprite rectangle without modifying the PNG pixels.

Prompt:
Edit target: the attached furniture contact sheet. Extract ONLY the wooden computer desk near the upper middle-left, approximately bounding box x=442..588, y=392..545 in the 1242x1660 source. It is the desk without a chair, with a dark-screen monitor, keyboard, mouse, green potted plant on the left and two small accessories on the right. Make a transparent-background cutout of this EXACT existing desk. Preserve the original design, colors, three-quarter perspective, proportions and existing illustration details faithfully. Remove the white background and all other furniture. Do not invent or redesign any elements. Isolated single complete computer desk, tight crop with modest transparent padding, no cast background or floor, no text, no labels. Save the transparent PNG into the local filesystem for importing as a Unity sprite.

Project asset: ComputerDesk.png
Unity tile: ComputerDeskTile.asset
Scene: Assets/Scenes/L2_House.unity, GF/DadTVRoom/TV Room Decoration/Computer Desk Grid.

## Pixel version (2026-12-15)

`ComputerDesk_Pixel.png` (34x37 px, 16 px per unit, point filter, pivot bottom-centre like the original) is used in the scene instead of the
high-resolution `ComputerDesk.png`, so the desk matches the map's 16 px pixel art.
Made directly from the same source image the user supplied (a 小红书 / Xiaohongshu post image,
1242x1660, desk at x 436..594, y 388..550): white background removed, box-downscaled to 34x37 px (the original sprite's size in the scene),
reduced to 32 colours (greens of the plant kept), 1 px dark outline added. No generative tool was used
for this step. Licence: the user states the source image is open source; the original author and
licence text were not found. The original `ComputerDesk.png` is kept unchanged.
