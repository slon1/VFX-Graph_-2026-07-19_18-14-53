# G1b Streamline, режим A

Чередование `InkTide_G1_Perf` и `InkTide_G1b_Perf`. `count=10000`, камера 22,5, экран `1520x720`.

| file | scene | mode | wakefulness | frameAvg DONE | gpuCyclesPerFrame | nonFragment | fragment | activeMHz |
|---|---|---|---|---:|---:|---:|---:|---:|
| Capture_G1b_G1_Perf_A1.csv | InkTide_G1_Perf | A | Awake | 16.72 | 2068481 | 0.609 | 0.447 | 123.7 |
| Capture_G1b_G1b_Perf_A1.csv | InkTide_G1b_Perf | A | Awake | 16.72 | 3092396 | 0.737 | 0.291 | 185.0 |
| Capture_G1b_G1_Perf_A2.csv | InkTide_G1_Perf | A | Awake | 16.72 | 1955446 | 0.632 | 0.432 | 117.0 |
| Capture_G1b_G1b_Perf_A2.csv | InkTide_G1b_Perf | A | Awake | 16.72 | 3190077 | 0.716 | 0.309 | 190.8 |

`gpu-metrics.ps1` на всех четырёх захватах вышел с кодом 1 и строкой `INVALID activeMHz below 600`. Циклы на кадр записаны.
