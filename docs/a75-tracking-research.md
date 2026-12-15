# Original A75 tracking — firmware 0x0027

## Observations

The original A75 guarded reader receives three 0xB7 input reports, carrying 59 + 59 + 8 single-byte samples. The previous display divided each byte by 100 and appended mm. Its maximum representable number was 2.55, independent of mechanical switch travel. A previously recorded official-driver session contained values as high as 254 (including repeated 254 readings); this confirms the byte range, not physical calibration or bottom-out travel. The 2.0 mm actuation configuration ceiling is a separate setting constraint.

The inherited [protocol findings](protocol-findings-keybord-net-cn.md) describe an older official web bundle using a 200-count denominator for OldHighPrec visualization. That is evidence of a display convention, not a measured calibration curve. The independent [DrunkDeerSDK](https://github.com/deerios/DrunkDeerSDK) also distinguishes Standard, Kun and HighPrecision scales. Neither establishes a physical conversion for this particular keyboard at bottom-out. Do not assume 255 means 3.8 mm or increase the guarded AP limit.

The owner reports that the official driver shows a bar without a millimetre label and that the bar reaches its maximum slightly before the key bottoms out. The estimated physical displacement is not a calibrated measurement. This does not establish the official bar's exact scaling.

RC9.2 displays a bar and rounded percentage of the original sensor byte (0–255), with the existing display-only deadband of 20 counts. This is a percentage of the reported sensor range, not of mechanical travel or of the actuation setting range. The USB reader, start/stop commands, firmware checks, slot mapping and profile writes are unchanged.

## Further verification

1. Close A75 Control Lab via the tray. Open the official web driver and enable its normal tracking view. Slowly press and release one key, then hold it at bottom-out. Note the official numerical reading or bar behavior; repeat for another key.
2. Compare with the same key in Control Lab (never open both drivers at once). A raw reading and official visual reading can establish display equivalence, but physical millimetres need a calibrated displacement measurement.
3. If permitted by the applicable terms and law, use the browser's developer tools to inspect the loaded JavaScript or passively observe the normal WebHID reports. Existing capture scripts in A75Lab do not need new USB commands. Keep proprietary bundles and personal captures out of the public repository. Do not flash firmware, replay unknown commands or bypass the identity checks.

The vendor's [terms](https://drunkdeer.com/policies/terms-of-service) restrict reverse engineering except where permitted by law or license. Prefer independent interoperability observations and existing public documentation; do not redistribute proprietary code or assets.
