# Skyward Botanical Observatory

Final Project Grafika Komputer: scene 3D interaktif di Unity (URP). Pemain menjelajahi observatorium botani berkubah
kaca di atas pulau yang melayang di antara awan. Dari konsol di dalam kubah, cuaca bisa diganti, dan setiap cuaca
punya pencahayaan lengkapnya sendiri.

| | |
|---|---|
| Unity | **6000.6.12f1** (Unity 6), Universal Render Pipeline 17.6 |
| Platform | Windows 64-bit |
| Build | <!-- LINK_BUILD --> |
| Video demo (3–5 menit) | <!-- LINK_VIDEO --> |
| Repository | https://github.com/Kenzy-TC/Project-FP-EAS-Grafkom |

## Anggota & kontribusi

| Nama | NRP | Kontribusi |
|---|---|---|
| ______________ | ______________ | **Art & lighting** — blockout dan modelling Blender (pulau, kubah observatorium, planter, Orrery, konsol, tuas, teleskop), UV & tekstur buatan sendiri, material PBR + remap material asset eksternal, setup lighting (sun mixed, lampu baked, light probes, reflection probe), bake 3 lightmap scenario, Global Volume & volume per cuaca, kamera sinematik, perekaman video demo |
| ______________ | ______________ | **Interaksi, shader & optimasi** — first-person controller, sistem interaksi (tuas cuaca, Orrery core, teleskop, plakat info) + HUD/prompt, WeatherController & switch lightmap runtime, 3 Shader Graph (kaca, daun bergoyang, triplanar batu berlumut) + skybox blend, partikel (spora, hujan, kabut, burst tuas & Orrery), optimasi (static batching, SRP Batcher, LOD, occlusion culling, preset grafis) + benchmark before/after, README & CREDITS |

---

## 1. Konsep

Para botanis membangun **Skyward Botanical Observatory**, kubah kaca berangka kuningan, di atas pulau batu yang melayang.
Di dalamnya tumbuh tanaman bioluminesen. Di tengah aula berdiri **Orrery**, model tata surya mekanis.
Konsol di sisi utara mengendalikan iklim kubah:

| Mode | Suasana |
|---|---|
| **Golden Clear** | matahari sore keemasan, kabut tipis, Orrery berputar normal |
| **Mystic Rain** | langit mendung, hujan dan kabut tanah, kaca basah, lampu gantung lebih terang |
| **Aether Wind** | langit berkabut kebiruan, tanaman bergoyang kuat, Orrery berputar sangat cepat |

Area yang bisa dijelajahi: **dermaga kedatangan** (titik spawn), jembatan, **aula utama** di bawah kubah,
dan **balkon observasi** di belakang kubah dengan teleskop.

## 2. Cara menjalankan

**Build:** unduh build, ekstrak, lalu jalankan `SkywardObservatory.exe`.

**Dari source:**
1. Clone repository ini, lalu buka foldernya dengan Unity **6000.6.12f1** lewat Unity Hub (Add project from disk).
2. Buka `Assets/Scenes/Observatory.unity`, lalu tekan Play.
3. Opsional: scene bisa dibangun ulang dari nol lewat menu **Skyward**, dijalankan berurutan:
   1. Project Setup
   2. Build Materials
   3. Build Scene
   4. Bake Lighting Scenarios
   5. Bake Occlusion + Make BEFORE Scene
   6. Build Player

## 3. Kontrol

| Tombol | Fungsi |
|---|---|
| W A S D / Mouse | berjalan / melihat |
| Shift / Spasi | lari / lompat |
| **E** atau klik kiri | interaksi (prompt muncul saat crosshair mengarah ke objek) |
| 1 / 2 / 3 | pintasan cuaca Cerah / Hujan / Angin |
| C | kamera sinematik (Esc / C untuk keluar) |
| H | panel bantuan |
| F3 | statistik performa (FPS, ms, batches, SetPass, segitiga, memori) |
| F4 | SRP Batcher on/off (perbandingan langsung) |
| F5 | preset grafis Ultra / Performance |
| F9 | benchmark otomatis |
| F12 | screenshot |
| R | kembali ke dermaga |
| Esc | jeda; juga menutup panel info dan teleskop |

## 4. Interaksi (4 jenis)

| # | Objek | Aksi | Efek |
|---|---|---|---|
| 1 | 3 tuas di **konsol cuaca** | ganti cuaca | lightmap, probe, langit, kabut, cahaya matahari, post-processing, partikel, `_RainAmount` / `_WindStrength`, dan kecepatan Orrery ikut berubah. Tuas beranimasi, lampu indikator menyala, dan muncul **burst** percikan (VFX_LeverBurst) |
| 2 | **Inti Orrery** | sentuh inti surya | burst VFX_OrreryPulse, kilatan cahaya, lalu cincin dan partikel energi berputar sampai 4× lebih cepat dan pelan-pelan kembali normal |
| 3 | **Teleskop** di balkon | melihat melalui teleskop | kamera pindah ke eyepiece, FOV menyempit (zoom), mouse mengarahkan tabung, dan Volume "scope" aktif (vignette, lens distortion, chromatic aberration) |
| 4 | 4 **podium info** | membaca | panel informasi tentang dermaga, Orrery, flora, dan balkon |

Script interaksi:
- Semua interaksi lewat `PlayerInteraction`: raycast dari tengah layar ke layer **Interactable** (layer 6), jarak 3 m.
- Setiap objek mengimplementasikan `IInteractable`.
- Semua objek yang dilalui pemain punya collider: mesh collider untuk lantai, kubah, kaca, jembatan, dan balkon; box/capsule collider untuk properti.

## 5. Lighting

**Hierarki lampu** (`Lighting/` di scene):

| Lampu | Mode | Warna | Intensitas | Range | Catatan |
|---|---|---|---|---|---|
| Directional Light_Sun | **Mixed** | #FFB469 | 2.2 | – | rotasi (28, −45, 0), soft shadow, strength 0.85 |
| Light_HangingLamp ×4 | Baked | #FFD29D | 3.5 | 8 | |
| Light_Bio ×4 | Baked | #4DEEEA / #B565FF | 2 | 4.5 | |
| Light_Lantern ×6 | Baked | #FFC98A | 2.4 | 6 | lentera Poly Haven di tiang lampu dermaga & balkon |
| Light_OrreryCore | **Realtime** | #7DF9FF | 4 | 6 | ikut berkedip saat inti disentuh |

**Probe dan lingkungan:**
- **Light Probe Group:** probe di ketinggian 0.5 m dan 1.8 m di sepanjang semua jalur, ditambah probe di area tanaman dan volume kubah.
- **Reflection Probe:** Baked, posisi y 3.5, box 22×16×22, resolusi 256, box projection.
- **Fog:** Exponential Squared, #8FA8C8, density 0.008. Warna dan density berubah per cuaca.

**Lighting Settings:**
- Baked GI dengan mode **Baked Indirect**.
- Lightmapper Progressive CPU. Progressive GPU tidak tersedia di GPU Intel UHD 620 kami.
- Resolusi 16 texel/unit, ukuran maksimal 1024, lightmap terkompres, denoiser OpenImageDenoise, Non-Directional.
- Objek statis memakai Contribute GI dan *LightmapUV* buatan sendiri (UV channel 2, margin 0.02).

**Dua kondisi cahaya lebih yang bisa diganti saat runtime, dengan lightmap yang benar:**
- Setiap cuaca di-bake terpisah menjadi `LightmapScenario` (`Assets/Lighting/Scenarios/`). Isinya: lightmap, SH light probe, ambient SH, dan tekstur reflection probe.
- `WeatherLightingSwitcher` menukar data baked ini saat cuaca berganti (`LightmapSettings.lightmaps`, `lightProbes.bakedProbes`, `RenderSettings.ambientProbe`, `ReflectionProbe.bakedTexture`).
- Indeks lightmap tiap renderer sama di semua skenario karena di-bake dari geometri dan parameter yang sama.
- Pertukaran disembunyikan di dalam penurunan exposure singkat. Saat berganti ke hujan, ada dua kilatan petir.
- Bagian realtime ditransisikan halus oleh `WeatherController`: warna dan intensitas matahari, fog, parameter global shader, dan emisi partikel.
- Langit di-cross-fade dengan shader `Skyward/SkyboxBlend`: 2 HDRI equirect, horizon mengikuti warna fog.

## 6. Material & tekstur

Material PBR di URP Lit memakai peta Base Color, Normal, MetallicSmoothness (R = metallic, A = smoothness), dan AO.

| Material | Tekstur |
|---|---|
| `M_Floor_Tiles`, `M_Brass_Aged` | **tekstur buatan sendiri** (procedural NumPy): ubin krem/celadon dengan inlay kuningan; kuningan tua dengan patina verdigris |
| `M_Brass_Polished`, `M_Pot_Stone`, `M_Console_Marble`, `M_Soil`, `M_Wood_Deck` | tekstur CC0 dari ambientCG |
| Properti Poly Haven | material masing-masing; daun pakai alpha clip |

Pengaturan impor tekstur (`SkywardImport`):
- Ukuran maksimal 1024; 2048 untuk permukaan hero.
- Kompresi BC7 (BC5 untuk normal map, BC6H untuk HDRI), mipmap aktif.
- Normal map pakai format OpenGL.

## 7. Shader Graph (3)

| Shader Graph | Dipakai di | Parameter exposed | Cara kerja |
|---|---|---|---|
| **SG_ObservatoryGlass** | `M_ObservatoryGlass` → SM_Dome_Glass | `_BaseTint`, `_EdgeColor`, `_FresnelPower`, `_Smoothness`, `_FrostNormalMap`, `_FrostTiling` | Fresnel mencampur warna dasar dan warna tepi (warna dan alpha). Normal map embun (Tiling & Offset) dikalikan oleh global **`_RainAmount`**. Hujan juga menaikkan opacity dan menurunkan smoothness. Transparan, dua sisi, tidak menulis depth, tidak menghasilkan bayangan |
| **SG_FoliageWindGlow** | `M_BioPlant_Foliage` → pakis & pohon | `_BaseMap`, `_BaseColor`, `_WindSpeed`, `_WindScale`, `_GlowColor` (HDR), `_GlowIntensity`, `_GlowFresnelPower` | **Vertex:** noise dari posisi world XZ + waktu dikalikan **vertex color R** (0 di akar, 1 di ujung) dan global **`_WindStrength`**, lalu menggeser posisi vertex. **Fragment:** emisi Fresnel berdenyut (Sine Time) |
| **SG_TriplanarMossRock** *(tambahan)* | `M_Island_Rock` → pulau melayang | `_RockMap`, `_RockNormal`, `_MossMap`, `_Tile`, `_MossAmount`, `_MossSharpness`, `_MossTint`, `_Smoothness` | Triplanar tanpa UV. Lumut muncul di permukaan yang menghadap ke atas (mask dari normal.y). Saat hujan, batu lebih gelap dan lebih mengilap (`_RainAmount`) |

`_RainAmount` dan `_WindStrength` adalah property global (tidak di-expose) yang diatur oleh
`Shader.SetGlobalFloat` dari `WeatherController`.

## 8. VFX (Particle System)

| VFX | Jenis | Nilai utama |
|---|---|---|
| VFX_GlowingSpores | ambient | (0, 2.5, 0), box 14×5×14, lifetime 4–7, size 0.03–0.08, rate 25, noise 0.35/0.4/0.15, additive, fade in/out |
| VFX_WeatherRain | cuaca | (0, 14, 0), box 24×1×24, speed 14–18, gravity 1.5, rate 450, stretched billboard 4.5. Partikel mati saat masuk trigger sphere kubah, jadi tidak ada hujan di dalam kubah |
| VFX_GroundMist | cuaca | child hujan, box 14×0.3×14, size 2.5–4, alpha 0.08, rate 15 |
| VFX_OrreryEnergy | interaktif | child SunCore, Local space, sphere r 1.2 (shell), orbital Y 1.5, radial −0.2, #38F8FF ×2.5 |
| VFX_LeverBurst ×3 | **burst** | percikan saat tuas ditarik (warna mengikuti mode) |
| VFX_OrreryPulse | **burst** | gelombang energi saat inti Orrery disentuh |

VFX yang terhubung ke interaksi:
- Tuas mengatur emisi hujan, kabut, dan energi Orrery lewat `WeatherController`.
- Tuas juga memicu burst percikan.
- Sentuhan pada inti Orrery memicu pulse.

## 9. Post-processing & kamera

**Global Volume `VP_Global`:**
- Tonemapping ACES.
- Bloom: threshold 1.05, intensity 0.45, scatter 0.65.
- Color Adjustments: post exposure 0.1, contrast 10, saturation 8.
- Vignette 0.25 / 0.40.
- Depth of Field Gaussian (35–140 m) untuk pulau di kejauhan.

**Volume tambahan:**
- **AO:** URP menyediakan AO sebagai renderer feature SSAO di `PC_Renderer` (intensity 0.8, radius 0.35).
- **Per cuaca:** White Balance dan Color Adjustments, dengan weight di-blend saat cuaca berganti.
- Volume untuk transisi, teleskop, dan DOF Bokeh sinematik.

**Kamera:**
- **Kamera first-person:** tinggi mata 1.70 m, FOV 60, near clip 0.15, MSAA 4x, HDR.
- **Kamera sinematik** (C): 7 shot dolly dengan easing, letterbox, fade antar-shot, dan DOF Bokeh yang fokusnya mengikuti subjek. Beberapa shot otomatis mengganti cuaca.

## 10. Optimasi & perbandingan performa

Perbandingan **BEFORE** (`Observatory_Before.unity`) vs **AFTER** (`Observatory.unity`):
- Scene, lightmap, dan posisi kamera identik.
- Pengukuran dengan `Benchmark.cs`: 5 titik kamera tetap × 2 cuaca (cerah & hujan), warm-up 2 detik, sampling 5 detik, resolusi 1920×1080.

| Optimasi | BEFORE | AFTER |
|---|---|---|
| Static flags | hanya Contribute GI | Contribute GI + Batching + Occluder + Occludee Static |
| Occlusion culling | tidak | di-bake (smallest occluder 2, hole 0.25, backface 100) |
| SRP Batcher | off | on |
| LOD Group | LOD0 saja | 45% / 20% / 5%, cross-fade (pulau utama tidak di-cull) |
| Shadow casters | semua renderer | kaca, daun, properti kecil, dan lampu tanpa bayangan |
| Partikel (overdraw) | spores 200, hujan 1500, kabut 60 | spores 150, hujan 1200, kabut 25 |
| Tekstur | sumber (2K–4K, RGBA) | 1024/2048, BC7/BC5/BC6H, mipmap |

**Perangkat uji:** laptop Intel Core i7-8565U, GPU terintegrasi **Intel UHD Graphics 620**, RAM 8 GB, Windows 10, Direct3D 11.
Build Release, layar penuh 1920×1080, VSync off. Data mentah: `Docs/Benchmark/benchmark_*.csv`.

**Kolom yang dibandingkan:**
- **BEFORE:** baseline, preset Ultra.
- **AFTER – Ultra:** semua optimasi di tabel atas, dengan setting render sesuai panduan (MSAA 4x, SSAO, 4 cascade).
- **AFTER – Performance:** optimasi yang sama, ditambah preset render untuk iGPU (tombol **F5**): FXAA menggantikan MSAA 4x, render scale 0.8, SSAO off, 2 shadow cascade, DOF/HQ bloom off, LOD bias 0.6.

**Cuaca Golden Clear (cerah)** — rata-rata 5 titik kamera, 1920×1080

| Metrik | BEFORE | AFTER – Ultra | AFTER – Performance | Δ BEFORE→AFTER Ultra | Δ BEFORE→AFTER Perf. |
|---|---|---|---|---|---|
| FPS rata-rata | 15.3 | 17.5 | 31.9 | +14% | +109% |
| ms / frame | 66.2 | 58.6 | 32.1 | -12% | -52% |
| 1% low FPS | 14.1 | 15.5 | 25.5 | +10% | +81% |
| SetPass calls | 145 | 80 | 53 | -45% | -64% |
| Draw calls | 610 | 532 | 301 | -13% | -51% |
| Segitiga (termasuk shadow pass) | 1,241,017 | 1,109,202 | 589,166 | -11% | -53% |
| Vertex | 1,159,258 | 1,061,202 | 558,979 | -8% | -52% |
| Shadow casters | 381 | 189 | 120 | -51% | -69% |
| Memori terpakai (MB) | 308 | 298 | 298 | -3% | -3% |

**Cuaca Mystic Rain (hujan)** — rata-rata 5 titik kamera, 1920×1080

| Metrik | BEFORE | AFTER – Ultra | AFTER – Performance | Δ BEFORE→AFTER Ultra | Δ BEFORE→AFTER Perf. |
|---|---|---|---|---|---|
| FPS rata-rata | 14.2 | 15.7 | 30.8 | +11% | +117% |
| ms / frame | 71.4 | 64.6 | 33.1 | -10% | -54% |
| 1% low FPS | 13.0 | 14.2 | 27.7 | +10% | +113% |
| SetPass calls | 147 | 82 | 54 | -44% | -63% |
| Draw calls | 612 | 534 | 303 | -13% | -50% |
| Segitiga (termasuk shadow pass) | 1,242,023 | 1,110,142 | 590,095 | -11% | -52% |
| Vertex | 1,161,270 | 1,063,081 | 560,837 | -8% | -52% |
| Shadow casters | 381 | 189 | 120 | -51% | -69% |
| Memori terpakai (MB) | 309 | 298 | 298 | -4% | -3% |

**FPS per titik kamera** (cerah / hujan)

| Titik kamera | BEFORE | AFTER – Ultra | AFTER – Performance |
|---|---|---|---|
| 01_Dock | 15.5 / 15.3 | 21.8 / 15.6 | 32.8 / 31.6 |
| 02_HallEntrance | 13.3 / 11.7 | 14.3 / 13.5 | 27.1 / 26.6 |
| 03_Console | 14.6 / 13.6 | 16.3 / 15.5 | 30.6 / 29.0 |
| 04_Garden | 14.4 / 13.7 | 15.6 / 14.9 | 27.1 / 28.1 |
| 05_Exterior | 18.6 / 16.7 | 19.3 / 19.0 | 42.1 / 38.5 |

**Analisis:**
- **Optimasi scene bekerja di sisi CPU dan draw call:**
  - SetPass calls turun **sekitar 45%** (SRP Batcher + material bersama).
  - Shadow casters turun **51%**.
  - Draw calls turun 13%, dan segitiga turun 11% (LOD Group + bayangan dimatikan untuk kaca, daun, properti kecil, dan pulau).
- **FPS hanya naik 11–14%** di preset Ultra, karena laptop uji dibatasi oleh *fill-rate* GPU: biaya per piksel di 1920×1080, bukan jumlah draw call. Contohnya MSAA 4x, SSAO, shadow 4 cascade, kubah kaca transparan yang menutupi layar, bloom, dan DOF.
- **Preset Performance** menurunkan biaya per piksel itu, sehingga FPS naik **lebih dari 2×** (sekitar 31 FPS). Kualitas visualnya tetap mirip; perbandingannya ada di `Docs/Benchmark/*_HallEntrance_clear.png`.
- **Target 60 FPS di 1080p belum tercapai** di iGPU ini, dan kami laporkan apa adanya. Di GPU diskrit, preset Ultra dipakai otomatis. Preset Performance otomatis aktif bila GPU terdeteksi Intel.
- **Dua counter tidak tersedia:** "Batches" dan memori GPU tidak diekspos Unity pada build Release (tertulis n/a di CSV). Data lain berasal dari `ProfilerRecorder`.

**Data statis dari editor** (`Skyward > Diagnostics > Optimization Report`):
- Tekstur: 89 file, total sumber 594 MB bila RGBA32 + mipmap. Setelah impor (BC7/BC5/BC6H, maks 1024/2048) menjadi 255 MB.
- Lightmap: 1 × 1024 per cuaca (resolusi 16 texel/unit, terkompresi). Bake CPU sekitar 7 menit untuk 3 cuaca.

## 11. Screenshot

Diambil dari build (1920×1080, preset Ultra, otomatis oleh benchmark). Semua ada di `Docs/Screenshots/`.

| | |
|---|---|
| ![Dermaga](Docs/Screenshots/01_GoldenClear_Dock.png) | ![Aula](Docs/Screenshots/02_GoldenClear_HallEntrance.png) |
| Dermaga kedatangan, Golden Clear | Aula utama & Orrery, Golden Clear |
| ![Konsol](Docs/Screenshots/03_GoldenClear_Console.png) | ![Eksterior](Docs/Screenshots/04_GoldenClear_Exterior.png) |
| Konsol cuaca (tuas & lampu indikator) | Pulau melayang dari luar |
| ![Aula hujan](Docs/Screenshots/05_MysticRain_HallEntrance.png) | ![Dermaga hujan](Docs/Screenshots/06_MysticRain_Dock.png) |
| Aula, Mystic Rain (lightmap skenario hujan) | Dermaga, Mystic Rain |

## 12. Struktur proyek

```
Assets/
  Art/Models/Own/        model FBX buatan sendiri (Blender)
  Art/External/          model & tekstur CC0 (Poly Haven / ambientCG)
  Art/Textures/Own/      tekstur buatan sendiri
  Art/HDRI/              3 HDRI langit
  Art/Materials/         material URP & Shader Graph
  Shaders/               3 Shader Graph + SkyboxBlend.shader
  Scripts/Observatory/   script runtime
  Editor/Observatory/    pipeline editor (menu "Skyward")
  Lighting/              Lighting Settings + 3 LightmapScenario
  Scenes/                Observatory.unity (utama), Observatory_Before.unity (baseline)
  Settings/              URP asset, renderer, volume profile
SourceTools~/            script Blender & Python yang membuat model/tekstur/shader graph (+ .blend), bench_table.py
Docs/                    screenshot & data benchmark
```

## 13. Aset eksternal & lisensi

Semua aset eksternal berlisensi **CC0 1.0** (ambientCG & Poly Haven). Daftar lengkap ada di **[CREDITS.md](CREDITS.md)**:
nama aset, tempat dipakai, URL sumber, pembuat, dan lisensinya.
