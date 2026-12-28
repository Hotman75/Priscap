# Licenses that a package does not carry

`pdfium/` holds the licenses of PDFium and of the libraries built into `pdfium.dll`: the NuGet package has none.
They were taken from the sources of the version named in `Directory.Packages.props` (branch `chromium/8230`), except
libpng and brotli, taken from the main branch of Chromium and of brotli. Some may cover a library that this build leaves out.

When PDFium is updated, look at them again, then run `ui/scripts/build-notices.mjs`, which adds them to
`THIRD-PARTY-NOTICES.md`.
