# TASKS.md — Ajan Görev Panosu

Kurallar: `AGENTS.md` §4. Görev almadan önce bu dosyayı güncelle; bitince kilidi kaldır ve devir notu yaz.
Yol haritasının tamamı `SHADOW_DUEL_PLAN.md` §4'te; burada sadece **şu an üzerinde çalışılanlar** durur.

## Kilitli Dosyalar
| Dosya / Klasör | Ajan | Branch | Başlangıç |
|---|---|---|---|
| — | — | — | — |

## Aktif Görevler
<!-- Örnek:
- [ ] **Taktik Silah Feneri (T)** — Claude — `claude/flashlight`
  - Dosyalar: WeaponSystem.cs, HumanCharacter.cs, LanNetworkManager.cs
-->

## Sıradaki (Sahipsiz)
- [ ] LAN testi (iki bilgisayar): fener, kırılma, ekipman, süre bitişi, tekrar oyna, saat/kesinti/lastik/bıçak/silah atma paketleri.

## Devir Notları (en yeni üstte)

### 2026-12-18 — Antigravity — Fener konisi siper kırpması ve tur sonu fişek temizliği
- Yapılan:
  - **Fener Konisi & Siper Kırpması (`WeaponSystem.cs`, `FlashlightCone.cs`, `VolumetricBeam.shader`, `HumanCharacter.cs`):** 1. şahıstaki yapay 3B koni kaldırıldı (yalnızca gerçek gölge atan `SpotLight` kullanılıyor); 3. şahıs fener sisi her karede 24 ışınla (`Physics.RaycastNonAlloc`) katı kutu/duvar yüzeyinde kırpılacak ve URP sahne derinliği (`SampleSceneDepth`) ile temas noktalarında yumuşak dağılacak şekilde yenilendi — artık kutuların arkasına geçmiyor.
  - **Tur Sonu Fişek Temizliği (`ThrowableUtility.cs`):** `OnDestroy()` içinde sahnede köksüz kalan `FlareLight` (ve altındaki `FlareGlow`), `flareLoop` ve `FlareInkSplash` kesin olarak yok ediliyor; `DestroyAll()` sahnedeki tüm `ThrowableUtility` örneklerini süpürüyor.
- Nasıl test edildi: Unity 6000.7.0f1 Play Mode otomatik doğrulamasında 12/12 assertion geçti (`FlareLight`/`FlareGlow`/`FlareInkSplash`/`ThrowableUtility` yeni turda 0; 1. şahısta 3B koni yok; 3. şahıs konisi 8.50m yerine kutu önünde 1.08m'de kesildi), ardından temiz batchmode derleme `EXIT=0`.
- Bilinen sorunlar: Yok.
- Sıradaki adım: İki bilgisayarlı LAN testi ve PR #11 / PR #12 birleştirmesi.

### 2026-12-17 — Antigravity — CARBON CHALK Revizyonu: Silahlar, Tutuşlar ve Gerçek Kesinti Karanlığı
- Yapılan:
  - **Gerçek Kesinti Karanlığı & Işık-Tepkili Tebeşir Hatları (`CarbonChalk.shader`, `ArenaLightingController.cs`, `CarbonChalkBuilder.cs`):** ForwardLit ve `SRPDefaultUnlit` Outline geçişleri artık gerçek ışıkla (`_CarbonChalkBlackout` + `_CLUSTER_LIGHT_LOOP` dinamik ışık döngüsü) sürülüyor. Kesintide fener kapalıyken tüm dünya materyalleri, duvarlar, sandıklar ve rakip zifiri obsidyen karanlığa gömülüyor; yalnızca fener (`T`), işaret fişeği (`4`), gece görüşü IR (`N`) veya namlu alevi değen yüzeylerde tebeşir çizgileri ve kraft dokuları canlanıyor.
  - **Carbon Chalk 2K Silahlar & 1. Şahıs Eller (`weapons_kit.py`, `fp_hands_kit.py`, `hands.py`, `WeaponSystem.cs`):** AK-47 (obsidyen çelik + sıcak kraft-turuncu lamine ahşap + tebeşir sürgü), Deagle (çift tonlu obsidyen gövde + kemik-tebeşir kızak/namlu), Karambit (obsidyen pençe + tebeşir ağız + koyu kızıl parmak halkası) ve 1. şahıs elleri (obsidyen eldiven + tebeşir dikiş + kemik-beyaz ceket kolu) Blender'da 2K yeniden fırınlandı; sol kol açısı (`AK_L`) ve 1. şahıs kadrajları (`AkHip`, `DeagleHip`, `KarambitHip`) revize edildi.
  - **3. Şahıs Tutuşlar, Duruş & Maske (`HumanCharacter.cs`, `soldier_kit.py`):** Omuza oturan AK-47 tutuşu, göğüs/göz hizasında çift elli Deagle tutuşu, içe toplu doğal dirsekler, dengeli ayak açıklığı, namlu altına sabitlenmiş temiz fener noktası ve siyah gaz maskesine gömülü dar kızıl vizör yarıkları (`VisorGlowL/R`, kesintide mesafeye göre kısılır) eklendi.
- Nasıl test edildi: Unity 6000.7.0f1 temiz batchmode derleme hatasız; Play Mode 1920×1080 çekimlerinde kesintide fener kapalı (zifiri karanlık) vs fener açık (yalnızca koni içi aydınlanma), AK-47/Deagle/Karambit 1. şahıs görünümleri ve rakibin 3. şahıs AK/Deagle tutuşları doğrulandı.
- Bilinen sorunlar: Yok.
- Sıradaki adım: İki bilgisayarlı LAN testi ve PR #11 / PR #12 birleştirmesi.

### 2026-12-17 — Antigravity — CARBON CHALK (Kit B) 3B Sanat Yönü ve Oynanış Hissi Dönüşümü
- Yapılan:
  - **Özel URP Shader'lar (`Assets/Art/Shaders/CarbonChalk.shader`, `VolumetricBeam.shader`):** Unity 6.7 Forward+ (`_CLUSTER_LIGHT_LOOP`) uyumlu grafik-roman kademeli ışıklandırma, dünya kilitli çapraz kalem taraması, `fwidth(geoNormalWS)` 3B iç kenar tebeşir/mürekkep çizgileri, materyal bazlı `SRPDefaultUnlit` dış siluet çizgisi, kesintide (`_CarbonChalkEdgeScale`) kararan ama fener/fişek vurunca parlayan tebeşir hatları ve kızıl vizör emisyonu.
  - **El Çizimi Tebeşir/Kraft Dokular (`Art/Source/generate_chalk_textures.py`, `Assets/Art/Textures/Arena/Chalk/`):** Obsidyen duvar/zemin/çelik/araba için el çizimi tebeşir konturlu dokular; delinebilir ahşap sandıklar için siyah mürekkep taramalı kraft-turuncu (`#E08A2E`) dokular.
  - **Kemik-Beyaz Kapüşonlu Rakip (`Art/Source/soldier_kit.py`, `SM_Soldier.fbx`, `HumanCharacter.cs`):** Kemik-beyaz kapüşon/ceket + siyah mürekkep maske/kayışlar + parlayan kızıl vizör lensleri (`VisorGlowL/R`), tüm 19 kemik ve hitbox birebir korundu; 3. şahıs hacimsel fener konisi ve ateş tepmesi (`TriggerShotKick`) eklendi.
  - **1. Şahıs Silahlar & Feel (`CarbonChalkBuilder.cs`, `WeaponSystem.cs`):** 2K PBR normal/detay dokuları korunarak `CarbonChalk` obsidyen + tebeşir kenar stiline geçirildi; kameraya head-bob eklemeden yalnızca silah modeline fare gecikmesi (sway), strafe eğimi ve iniş ağırlık düşüşü + hacimsel fener konisi eklendi.
  - **Akustik Zemin Halkaları & Kızıl Fişek (`AcousticRipple.cs`, `ThrowableUtility.cs`, `BotAI.cs`, `GameManager*.cs`):** Ayak sesi, kırık cam, sahte ses (Decoy), silah atışı ve son 15 sn sonar için zeminde yayılan camgöbeği (`#7CE8FF`) tebeşir ses halkaları; Road Flare altında parlayan kızıl (`#FF2438`) mürekkep sıçrama efekti.
  - **Grafik-Roman HUD (`GameUIManager.{Kit,Hud,Night}.cs`):** Obsidyen + 2px tebeşir çerçeveli + kızıl şeritli can/mermi/üst bar/sayaç/radar ve maç sonu kartı.
- Nasıl test edildi: Unity 6000.7.0f1 batchmode shader + C# derleme hatasız; Play Mode'da 1920×1080 bileşik ekran görüntüleriyle normal gece 1. şahıs düello, kemik-beyaz kapüşonlu + kızıl vizörlü rakip yakın çekimi, geniş arena görünümü ve elektrik kesintisi (Blackout) kontrastı görsel olarak doğrulandı.
- Bilinen sorunlar: Yok.
- Sıradaki adım: İki bilgisayarlı LAN testi ve PR #11 / `antigravity/carbon-chalk` birleştirmesi.

### 2026-12-17 — Antigravity — Oynanış mantık hataları ve LAN senkron düzeltmeleri
- Yapılan:
  - **Flashbang (`ThrowableUtility.cs`, `GameManager.Match.cs`):** Bakış açısı `dot <= 0.15` (yan/arka) iken körlük tamamen `0` yapıldı (NVG açıkken de beyazlama yok, yalnızca 4.5m içinde hafif kulak çınlaması); şeffaf araba camından (`BreakableGlass`) ışık geçer hale getirildi.
  - **NVG & Fişek Kamaşması (`PlayerController.cs`, `ThrowableUtility.cs`, `GameManager.Match.cs`):** Gündüz modunda `N` ile NVG açılması engellendi, düşük pilde boş tıklama sesi kaldırıldı, yanan Road Flare'e NVG ile bakınca kamaşma (`ComputeFlareGlare`) eklendi.
  - **Freeze / Round Sonu / Ölüm / Radar (`PlayerController.cs`, `WeaponSystem.cs`, `GameManager.cs`, `ProceduralAudio.Night.cs`):** Freeze time'da mouse tekerleği kilidi, round bittikten sonraki 2.2 sn'de oyuncu/bot aksiyon kilidi, ölümde 1. şahıs silah gizleme + yere düşen kamera yüksekliği, round başında kulak çınlaması sıfırlama (`StopEarRing`), maç sonu öncesi pürüzsüz flaş sönmesi, bakış açısı + LOS + ışık tabanlı adil gece radarı (`CanPlayerSpotEnemy`, hem Bot hem LAN).
  - **BotAI (`BotAI.cs`):** Duvar arkasındaki silah sesinin namlu alevi sanılması giderildi, kutu arkası wallbang kararı FPS bağımsız yapıldı, kesintide fener kullanma olasılığı artırıldı, kör iken zıplama/çömelme durduruldu, fener yön/mesafe dengesi ve lastik patlatma eklendi.
  - **Ekipman & Cam Tuzağı (`WeaponSystem.cs`, `ThrowableUtility.cs`, `BreakableGlass.cs`):** Duvar içi spawn önleme + oyuncu momentumu ekleme, fırlatma/equip sırasında fener duraklatma, Decoy için yüzey tabanlı ayak sesi, kırılan cam tuzağı için round boyu yerde kalan görsel cam kırıkları (`GlassFloorShard`).
  - **LAN Senkronu (`GameManager.Match.cs`, `WeaponSystem.cs`):** Host→Client `clock`, `blackout`, `sonar` senkronu; lastik patlatma (`break`), bıçak sallama/iz (`knife`) ve silah atma/alma (`drop` / `pickup`) paketleri eklendi.
- Nasıl test edildi: Unity 6000.7.0f1 Play Mode otomatik doğrulama testinde 13/13 assertion geçti (ön/arka/yan flash, NVG+arka flash, gündüz NVG engeli, flare NVG kamaşması, kalıcı cam kırığı + reset, fırlatmada fener duraklama, ölümde viewmodel gizleme, arka radar engeli); ardından temiz batchmode derleme hatasız.
- Test edilmedi: İki bilgisayarlı fiziksel LAN oturumu.
- Sıradaki adım: İki bilgisayarlı LAN testi.

### 2026-12-17 — Antigravity — Gece sesleri, arena detayları ve HUD/NVG görsel kontrolü
- Yapılan:
  1. **Kayıtlı gece sesleri:** ElevenLabs Sound Effects ile `flashlight_01.wav`, `flare_01.wav` (döngülü) ve `flashbang_01.wav` üretilip `process_audio.py` ile 44.1 kHz 16-bit mono WAV'a işlendi; `Art/Source/README.md` lisans/kaynak notu güncellendi.
  2. **Gece arena detayları (Aşama 3 sanat):** `night_arena_kit.py` ile özgün `SM_MetalBarrel`, `SM_WallLamp` (vurulabilir `WallLampGlass` → `BreakableLight`, sıcak kehribar gece ışığı, kesintide söner) ve `SM_WarningBeacon` (`WarningLamp`, gece kırmızı nabız, kesintide hızlı kırmızı flaş) üretildi; `make_layout.py` ve `ArenaSceneBuilder.AddMissing` ile 20 yeni parça `Arena.unity`'ye eklendi (`ArenaAssetPostprocessor` v5, `ArenaLightingController`).
  3. **Gece HUD ve Gece Görüşü görsel düzeltmeleri:** `NightVisionEffect.cs` içindeki URP `saturation = -100` (yeşil yerine griye çeviren) hatası `ChannelMixer` + `LiftGammaGain` + yerel `Spot` IR aydınlatıcı ile düzeltildi; `GameManager.cs` viewmodel overlay kamerasında tek geçişli post-processing açılarak silah ve ellerin de gece görüşüne girmesi sağlandı. `GameUIManager.Night.cs`'de maç sonu kartındaki buton taşması ve başlık şerit çakışması giderildi (üst koyu şerit + simetrik `Tekrar oyna` / `Ana menü` butonları), round sayacına koyu arka plan sekmesi, dinamik NVG pil barı hizalaması ve tükenen ekipmanların soluklaştırılması eklendi.
- Nasıl test edildi: Unity 6000.7.0f1 batchmode derleme hatasız; Play Mode'da 1920x1080 bileşik ekran görüntüleriyle freeze HUD, sonar + banner + tükenen ekipman, normal gece & kesinti gece görüşü (NVG + fener kamaşması), yeni arena detayları (jeneratör, variller, duvar lambaları, kırmızı uyarı lambaları) ve maç sonu ekranı görsel olarak doğrulandı.
- Bilinen sorunlar: Yok.
- Sıradaki adım: İki bilgisayarlı LAN testi (fener, kırılma, ekipman, süre bitişi, tekrar oyna paketleri).

### 2026-12-17 — Claude — Gece modelleri
- Yapılan: `props_kit.py` ile özgün `SM_RoadFlare`, `SM_Flashbang`, `SM_Decoy` (1K PBR, `MAT_*` Build Combat Materials ile); `night_arena_kit.py` ile `SM_FloodlightTower` (vurulabilir `LampGlass`) ve `SM_GeneratorBox` (`StatusLamp`). 4 kule köşelere, jeneratör batı duvarına (`make_layout.py`); yeni menü **TacticalArena → 3. Yeni Parçaları Sahneye Ekle** sahneyi baştan kurmadan ekledi (ışık haritaları korunuyor, yeni parçalar light probe ile aydınlanıyor). Kule camı gece parlıyor; jeneratör lambası gece yeşil, kesintide kırmızı yanıp sönüyor. Ekipman çarpışma kutuları modellere göre; Karambit geçici kaplaması kaldırıldı (artık `MAT_Karambit`).
- Nasıl test edildi: batch derleme hatasız; Play Mode'da 4 projektör bulundu ve yanıyor, lambalar ortaya bakıyor; kule, jeneratör (normal + kesinti), fişek/flaş/sahte ses ve karambit ekran görüntüleriyle kontrol edildi, hata yok.
- Bilinen sorunlar: birinci şahıs karambit görüntüsü ayrıca fotoğraflanmadı (aynı FBX materyali, dünyada doğru görünüyor).
- Sıradaki adım: yukarıdaki "Sıradaki" listesi.

### 2026-12-17 — Claude — Gölge Düellosu Aşama 1–3 kodu
- Yapılan: SHADOW_DUEL_PLAN.md Aşama 1–3'ün tüm kod görevleri. Gece/gündüz modu (`ArenaLightingController`), fener (T), vurulabilir projektörler, gece namlu ışığı, fişek/flaş/sahte ses (4/5/6, `ThrowableUtility`), cam kırığı çıtırtısı, 3 sn freeze + 45 sn round + ilk 7'ye + 7. rounddan taraf değişimi + maç sonu ekranı (`GameManager.Match.cs`, `GameUIManager.Night.cs`), son 15 sn sonar, sesleri ve feneri algılayan gece botu, gece görüşü (N, `NightVisionEffect`). Elektrik kesintisi kullanıcı isteğiyle her 10 sn'de bir, 5 sn, neredeyse zifiri karanlık.
- Kararlar: süre bitince canı fazla olan kazanır, eşitse puan yok (LAN'da host karar verir); round başına 1'er ekipman; bot ekipman atmaz; LAN'da gece modunu host belirler.
- Nasıl test edildi: Unity 6000.7.0f1 batch derleme hatasız; Windows build başarılı; Play Mode'da bot maçı otomatik oynatıldı (freeze, fener, ekipmanlar, flaş körlüğü, kesinti, round geçişleri, 7'de maç sonu) — hata yok; kesinti ve fener ekran görüntüleriyle kontrol edildi.
- Test edilmedi: LAN (iki makine gerekiyor), HUD'un görüntüsü (overlay ekran görüntüsüne girmedi), gece görüşü görüntüsü, botun gece davranışının ince ayarı.
- Sıradaki adım: yukarıdaki "Sıradaki" listesi.
<!-- Şablon:
### YYYY-AA-GG — <Ajan> — <Görev>
- Yapılan:
- Nasıl test edildi:
- Bilinen sorunlar:
- Sıradaki adım / kimde:
-->
