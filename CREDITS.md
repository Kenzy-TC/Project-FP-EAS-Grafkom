# Aset Eksternal & Lisensi

Semua aset eksternal di proyek ini berlisensi **CC0 1.0 Universal (Public Domain Dedication)**:
boleh dipakai, diubah, dan didistribusikan untuk keperluan apa pun (termasuk komersial) tanpa wajib atribusi.
Walaupun tidak wajib, sumber dan pembuatnya tetap kami cantumkan di bawah.

- Teks lisensi: https://creativecommons.org/publicdomain/zero/1.0/
- Lisensi ambientCG: https://docs.ambientcg.com/license/
- Lisensi Poly Haven: https://polyhaven.com/license

Semua file disimpan di `Assets/Art/External/<nama-aset>/` dan `Assets/Art/HDRI/`.
Setelah diunduh, teksturnya kami konversi ke format URP: BaseColor, Normal (OpenGL), MetallicSmoothness (R = metallic,
A = 1 − roughness) dan AO. Konversi ini dilakukan oleh script `SourceTools~/process_textures.py`.

## Tekstur PBR (ambientCG)

| Aset | Dipakai untuk | Sumber | Pembuat | Lisensi |
|---|---|---|---|---|
| Metal048A | `M_Brass_Polished`: rangka kuningan mengilap, tuas, rel | https://ambientcg.com/view?id=Metal048A | ambientCG (Lennart Demes) | CC0 1.0 |
| Travertine009 | `M_Pot_Stone`: pot batu, dinding bedeng, bingkai balkon | https://ambientcg.com/view?id=Travertine009 | ambientCG (Lennart Demes) | CC0 1.0 |
| Marble016 | `M_Console_Marble`: panel konsol, alas Orrery, podium info | https://ambientcg.com/view?id=Marble016 | ambientCG (Lennart Demes) | CC0 1.0 |
| Ground068 | `M_Soil`: tanah bedeng tanaman dan pot | https://ambientcg.com/view?id=Ground068 | ambientCG (Lennart Demes) | CC0 1.0 |
| Rock051 | `M_Island_Rock` (SG_TriplanarMossRock): batu pulau melayang | https://ambientcg.com/view?id=Rock051 | ambientCG (Lennart Demes) | CC0 1.0 |
| Moss002 | `M_Island_Rock` (SG_TriplanarMossRock): lumut di permukaan atas pulau | https://ambientcg.com/view?id=Moss002 | ambientCG (Lennart Demes) | CC0 1.0 |
| Planks023A | `M_Wood_Deck`: lantai dermaga dan jembatan | https://ambientcg.com/view?id=Planks023A | ambientCG (Lennart Demes) | CC0 1.0 |

## Model 3D (Poly Haven)

| Aset | Dipakai untuk | Sumber | Pembuat | Lisensi |
|---|---|---|---|---|
| Painted Wooden Bench | bangku di balkon & dermaga | https://polyhaven.com/a/painted_wooden_bench | Kirill Sannikov | CC0 1.0 |
| Lantern 01 | lentera pada tiang lampu dermaga & balkon | https://polyhaven.com/a/Lantern_01 | Rajil Jose Macatangay | CC0 1.0 |
| Potted Plant 01 | tanaman pot di pintu utara & dermaga | https://polyhaven.com/a/potted_plant_01 | Rico Cilliers | CC0 1.0 |
| Potted Plant 02 | tanaman pot di pintu utara | https://polyhaven.com/a/potted_plant_02 | Rico Cilliers | CC0 1.0 |
| Watering Can Metal 01 | properti di dekat bedeng | https://polyhaven.com/a/watering_can_metal_01 | Charles Nderitu | CC0 1.0 |
| Vintage Microscope | sudut riset botani | https://polyhaven.com/a/vintage_microscope | Luis José Fernández Rodríguez | CC0 1.0 |
| Book Encyclopedia Set 01 | sudut riset botani | https://polyhaven.com/a/book_encyclopedia_set_01 | John Malcolm | CC0 1.0 |
| Wooden Crate 01 | kargo dermaga, meja riset | https://polyhaven.com/a/wooden_crate_01 | James Ray Cock | CC0 1.0 |
| Boulder 01 | batu besar di tepi pulau | https://polyhaven.com/a/boulder_01 | Rico Cilliers | CC0 1.0 |
| Rock Moss Set 01 | batu berlumut di tepi pulau | https://polyhaven.com/a/rock_moss_set_01 | Kless Gyzen | CC0 1.0 |

## HDRI Langit (Poly Haven)

| Aset | Dipakai untuk | Sumber | Pembuat | Lisensi |
|---|---|---|---|---|
| Qwantani Sunset (Pure Sky) | langit & GI cuaca **Golden Clear** | https://polyhaven.com/a/qwantani_sunset_puresky | Greg Zaal, Jarod Guest | CC0 1.0 |
| Kloofendal Overcast (Pure Sky) | langit & GI cuaca **Mystic Rain** | https://polyhaven.com/a/kloofendal_overcast_puresky | Greg Zaal | CC0 1.0 |
| Kloofendal 28d Misty (Pure Sky) | langit & GI cuaca **Aether Wind** | https://polyhaven.com/a/kloofendal_28d_misty_puresky | Greg Zaal, Jenelle van Heerden | CC0 1.0 |

## Aset buatan sendiri (bukan eksternal)

- **Semua model `SM_*`** dimodelkan secara prosedural di Blender 5.2 (`SourceTools~/build_observatory.py`):
  kubah, kaca, lantai, bedeng, pot, Orrery, konsol cuaca, tanaman bioluminesen, pulau melayang, jembatan, dermaga,
  balkon, lampu gantung, tiang lampu, teleskop, dan podium info.
- **Tekstur sendiri** dibuat secara prosedural dengan Python/NumPy (`SourceTools~/process_textures.py`):
  - `T_FloorTiles_*` (ubin krem/celadon dengan inlay kuningan)
  - `T_BrassAged_*` (kuningan tua dengan patina verdigris)
  - `T_BioPlant_Atlas`
  - `T_Frost_Normal` (embun di kaca)
  - tekstur partikel `T_Particle_*`
- **Shader:** 3 Shader Graph (`SG_ObservatoryGlass`, `SG_FoliageWindGlow`, `SG_TriplanarMossRock`) dan `SkyboxBlend.shader`.
- **Script C#:** semua script di `Assets/Scripts/Observatory` dan `Assets/Editor/Observatory`.
- **Font UI:** LegacyRuntime (font bawaan Unity).
