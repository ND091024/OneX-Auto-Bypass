# Bundled signed module

`../modules/LpcIO.bin` is the unmodified official LpcIO module from PawnIO.Modules 0.2.12, licensed LGPL-2.1-or-later, Copyright (C) 2023 namazso <admin@namazso.eu> and contributors.

- Binary: 18,076 bytes; SHA-256 `B3896A1CAB0D808FCA31FE2EBCAE045D59DAC690DA87B17C858BB8DA357EB45E`.
- `LGPL-2.1-PawnIO-Modules.txt`: upstream license.
- `LpcIO-0.2.12.p`: corresponding module source.
- `PawnIO.Modules-0.2.12-source.zip`: complete upstream source archive including the build workflow and includes.
- Source commit: `40a95f0c812b09f78e05b2d5aa4614cbcef67b0a`.
- Release: https://github.com/namazso/PawnIO.Modules/releases/tag/0.2.12
- Source: https://github.com/namazso/PawnIO.Modules/tree/0.2.12

The separately installed PawnIO kernel driver is not bundled. No vendor executables are included. The app adapter is in ../src/PawnIoTransport.cs and ../src/Type1Protocol.cs. It accepts only the specific official signed module, and exposes only the two approved battery fields for the two intended Type 1 models. Changes to the adapter or module require rebuilding and revalidation; the current hash is an intentional runtime integrity check.
