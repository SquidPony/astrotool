# Horizon and site fixtures (synthetic)

All files here were written by hand for the tests, following the documented formats; none is copied from a real
export (HeyWhatsThat's and PeakFinder's terms do not clearly allow keeping their output in a repository, and
Stellarium's bundled landscapes are GPL), so the numbers are made up.

- `stellarium-geneve-style/landscape.ini`, `horizon_test.txt`: the polygonal landscape layout of the Stellarium User
  Guide, chapter "Landscapes" (guide/ch_landscapes_gz.tex, "Polygonal landscape" and "Location information"): a
  wrapped description line, a DMS [location], `polygonal_angle_rotatez = 2`, comment lines in the list.
- `stellarium-zd-grad.ini` / `.txt`: `polygonal_horizon_list_mode = azGrad_zdGrad` (gon, zenith distance).
- `heywhatsthat-horizon.csv`: the header and column order of HeyWhatsThat's `api/horizon.csv` as fetched
  2026-12-17 (`"bin bottom",azimuth,altitude,"distance (m)",latitude,longitude,"elevation (m amsl)"`), 0.125° bins
  for 0-1°, then sparse rows; values invented.
- `peakfinder-landscape.ini` / `peakfinder-horizon.txt`: a PeakFinder "Horizon for Stellarium" export as skyscapeR's
  importPeakFinder (R/peakfinder.R, skyscapeR 2.0.0) expects it: landscape.ini and horizon.txt, the word PeakFinder,
  decimal [location] values, a height of 0 m; the tests zip them.
- `sites-google-earth.kml`: Placemarks as Google Earth saves them (a Folder, a LineString to skip, a description in
  HTML, coordinates lon,lat,alt).
