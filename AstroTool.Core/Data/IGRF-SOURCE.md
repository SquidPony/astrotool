# IGRF-14 coefficients (igrf14coeffs.txt)

What: the 14th generation International Geomagnetic Reference Field, Schmidt semi-normalised Gauss coefficients in nT
for every 5-year epoch from 1900.0 to 2025.0 (degree 10 to 1995, degree 13 from 2000) and the predicted secular
variation for 2025.0-2030.0 (nT/yr). AstroTool uses it for the magnetic declination of a typed magnetic azimuth at the
date of the reading (`AstroTool.Core/Sky/Igrf.cs`, `NorthReference.cs`).

Source: IAGA Division V, Working Group V-MOD, released in late 2024; file as distributed by NOAA NCEI,
https://www.ngdc.noaa.gov/IAGA/vmod/coeffs/igrf14coeffs.txt (BGS distributes the same file).

Licence: the IGRF is released by IAGA for free use; NOAA distributes it as public data without restriction. Cite as
IGRF-14, IAGA Working Group V-MOD, with the NOAA NCEI distribution above (check the generation's paper in Earth,
Planets and Space for the formal citation when it is at hand).

Status: the file is **not yet in the tree**. Fetching it needs the owner's go-ahead (a download); then run
`scripts/fetch-igrf14.ps1`, note its SHA-256 here, run `dotnet test AstroTool.Core.Tests` and commit it. Until then
the app refuses an IGRF declination and asks for the declination stated with the survey instead.

SHA-256: (not fetched yet)

Accuracy as AstroTool states it: ±0.5° from 1945 (definitive models; NOAA's calculators quote declination "generally
within 30 minutes"; the crust's own field and daily variation are not in the model), ±1.0° before 1945 as a working
figure (non-definitive early models). NOAA's blackout zone (horizontal field under 2000 nT) is refused; its caution zone
(2000-6000 nT) is warned about.
