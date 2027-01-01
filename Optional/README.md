# City Lab and The Hive

This optional data mod registers two surface operations on the terrain already shipped with NDIV. City Lab supports Attack, Defense and Escort. The Hive supports Attack on the southern approach to the spire. These are inland alternatives. Hive Beach remains a separate naval operation. Underground maps and Black Marrow stay out of rotation.

## Enable for a wing

1. On every pilot's machine, including the lobby host, copy the entire `uf_surface` folder into NDIV's `mods` directory. The expected path is `mods/uf_surface/mod.json`. With the distribution ZIP, extract it directly into `mods`.
2. Enable United Front Surface Operations in MODS and restart NDIV. Check that everyone has the same version and multiplayer mod key before joining.
3. On the updated Director, open Setup → Campaign → Mission generation and enable **City Lab and surface Hive (requires uf_surface)**. Save and restart the Director. The corresponding setting in director.json is `"surface_operations": true`. It defaults to false.
4. Request fresh inland orders. The maps rotate with existing choices. The lobby host selects the generated mission and wing members join the briefing as usual.

The Director setting applies to the whole campaign. It cannot detect missing files on a pilot's computer. To revert, turn off the setting and restart the Director before removing the pack. Finish outstanding custom operations with the pack still enabled.

The pack contains only JSON. No terrain assets, game binaries or executable scripts are distributed. See [survey instructions](../Tools/Survey/README.md) for refreshing the charts after a game update.
