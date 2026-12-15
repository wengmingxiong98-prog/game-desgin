# Living room art — source notes (2026-12-15)

- `LR_*.png`: cropped from a user-supplied living-room furniture sheet (小红书 post, watermark 小红书号 94189072476; files `81a169433c6fd2a4e11325c07287fa15.jpg` / `f165d746f47c8847125bf0bc0c3d2204.jpg`). The user states this material is open source. The author and licence were not verified, and the original was not checked for how it was made.
- `GR_PoolTable.png`, `GR_Piano.png`: cropped from a user-supplied dark game screenshot (`1797323086235_a1a0e742fd9e5739dd6373a553b4522b.jpg`), then brightened and warmed (levels stretch, gamma 0.75, colour balance) so they fit the brighter house. The user states it is open source; the game, author and licence were not identified.
- Processing: rectangular crops; cream sheet background removed by colour flood fill from the crop border; piano background (teal rug) removed by colour key + largest-component mask. No generative AI or synthesized object details.
- The chandelier from the dark screenshot could not be separated cleanly from its background and was not used.
