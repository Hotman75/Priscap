# HP OfficeJet 5740 recordings

Answers of a real printer. The serial number, UUID, addresses, network name and
cartridge identifiers are fictitious, with the same length as the real ones.

| Folder | Content |
|---|---|
| `ipp/` | Get-Printer-Attributes: the printer at rest, then stopped by very low ink. Value types were not kept |
| `ledm/` | Pages of the embedded web server. `*.ink-very-low.xml` and `*.ink-acknowledged.xml`: before and after the ink alert was acknowledged on the printer; `*.acknowledge-*`: the request that did it, and its answer. `*.sleep-request.xml`: the request that changed the delay before sleep, and was taken; `*.key-sound-request.xml`: the same for the sound of the keys; `*.language-request.xml`: the same for the language of the screen. `ProductConfigCap.xml` is cut: only the two delays, the sound of the keys and the languages were kept |
| `escl/` | Scanner capabilities and status, one scan request, and the headers of its answer |

What tells how the printer was used is neutral, and the same in every file: counters that were not zero are 100
(so they do not add up), dates are 2000-01-01, the time since the start is 1000 seconds, the language is English
and the country is `unitedStates`.
