# Garden props — source notes (2026-12-15)

- `GD_*.png`: cut from a user-supplied isometric garden picture (小红书 post, watermark 小红书号 496823663; file `1797349828755_283fd37f0d6abca80e4cea6cd3f26a6c.jpg`). The user states this material is open source; the author and licence were not verified.
- Items: pine tree, three-tier fountain (basin only, outer stone rim dropped), umbrella table (chairs dropped), red / yellow / blue flower clumps.
- Processing: OpenCV GrabCut cut-out from the picture (pine trunk marked by hand as foreground), largest component kept, then box-downscaled to pixel size (~20 px per tile), alpha thresholded and reduced to 24 colours so it matches the pixel-art house. No generative AI or synthesized details.
