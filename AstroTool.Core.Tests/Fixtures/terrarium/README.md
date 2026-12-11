# Recorded terrain tile (test fixture)

`12/819/1607.png`: AWS Terrain Tiles, Terrarium encoding, fetched 2026-12-03 from
`https://s3.amazonaws.com/elevation-tiles-prod/terrarium/12/819/1607.png` (Chaco Canyon, New Mexico; covers
Pueblo Bonito). Elevation = R*256 + G + B/256 - 32768 m.

Source data at this zoom in the US: 3DEP (formerly NED) and SRTM, courtesy of the U.S. Geological Survey
(public domain). The tile set is AWS Open Data (Tilezen joerd); full attribution for all regions is in
`AstroTool.Core/Sky/TerrainTiles.cs` (`TerrariumHttpTileSource.Attribution`) and the app's Settings credits.
