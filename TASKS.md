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

### 2026-12-18 — Claude — AK-47 tutuşu yenilendi (1. şahıs)
- Yapılan: İki elin AK tutuşu gerçek fotoğraflara bakılarak baştan kuruldu. Açılar artık elle değil, `grip_solver.py` ile silahın yüzeyine temas hesabıyla bulunuyor. Sol başparmak düz ve tahtanın yanında; sağ elde işaret parmağı tetik korkuluğunun içinde, başparmak kabzayı sarıyor. İncelemede sol el artık açılmıyor.
- 2026-12-20: Sol bilek düzeltildi. Önkol artık elin devamı (bükülme 25°), manşet ile kol arasındaki açıklık kapandı; `grip_solver.py` bileği de hesaba katıyor (`wrist`, `top`).
- Tutuş değiştirmek için: `hands.py` içindeki `GRIPS` satırını değiştirip `fp_anims.py` çalıştırmak yeterli (doku yeniden pişirilmez).
- Nasıl test edildi: Play Mode'da bot maçı (hata yok), boşta/şarjör/çekme/inceleme ekran görüntüleri.
- Değişmedi: tabanca ve bıçak elleri, 3. şahıs tutuşu.

### 2026-12-18 — Claude — 1. şahıs el animasyonları
- Yapılan: Eldivenlere parmak kemikleri eklendi; şarjör değiştirme, boş şarjör değiştirme, silah çekme ve inceleme klipleri yapıldı (`fp_anims.py`, tamamı kendi üretimimiz). `FirstPersonArm.cs` klipleri oyunun kendi sürelerine göre oynatır; silah, şarjör, kızak ve mekanizma da aynı klipten hareket eder.
- Yeni davranış: `F` artık AK ve tabancayı da inceler (ateş veya şarjör değiştirme keser); tabanca boşalınca kızak geride kalır; mekanizma sesi yalnızca boş şarjör değiştirmede duyulur.
- Değişmedi: şarjör, çekme ve ateş süreleri, hasar, LAN paketleri.
- Nasıl test edildi: Play Mode'da bot maçı (ateş 7->6, incelemeyi kesti, şarjör 6->7, hata yok); 31 pozun oyun içi ekran görüntüsü; Windows build başarılı.
- Test edilmedi: LAN; hareketin akışı canlı oynanarak izlenmedi (kare kare bakıldı); seslerin zamanlaması kulakla kontrol edilmedi.
- Sınır: 3. şahısta (rakipte) şarjör değiştirirken el hareketi yok.
- Dikkat: `fp_hands_kit.py` yeniden çalıştırılırsa ardından mutlaka `fp_anims.py` çalıştırılmalı, yoksa eller kemiksiz kalır.
- Not: dal `claude/service-pistol` üstüne kurulu.

### 2026-12-18 — Claude — Yeni tabanca (Poly Haven `service_pistol`, CC0)
- Yapılan: Desert Eagle modeli ahşap kabzalı servis tabancasıyla değişti (`pistol_kit.py`). Dosya ve parça adları aynı (`SM_Deagle`, `SlideGroup`, `MagGroup`, `Hammer`); oyunda görünen ad "Tabanca". 1. şahıs eldivenleri, 3. şahıs tutuşu, namlu alevi/ışığı, fener noktası, kızak mesafesi ve HUD simgesi yeni modele göre ayarlandı.
- Değişmedi: hasar, şarjör (7), geri tepme, sesler, LAN paketleri.
- Nasıl test edildi: Play Mode'da bot maçı (ateş 7->6, şarjör 6->7, hata yok); duruş, ateş, şarjör ve 3. şahıs ekran görüntüleri; Windows build başarılı.
- Test edilmedi: LAN; silah çekme animasyonu ve yere atılan tabanca gözle kontrol edilmedi.
- Not: dal `claude/polyhaven-props` üstüne kurulu.

### 2026-12-18 — Claude — Poly Haven modelleri (CC0)
- Yapılan: `polyhaven_kit.py` ile 6 model (`SM_CarCovered`, `SM_BarrierConcrete`, `SM_UtilityBox_A/B`, `SM_RollerShutter`, `SM_FireEscape`); kaynak ve lisans `Art/Source/README.md`'de. Yeni menü **TacticalArena → 5. Poly Haven Parçalarını Kur** materyalleri (`MAT_PH_*`), DARKROOM tonunu ve sahne yerleşimini yapar. 15 parça sahnede: örtülü araba batıda (DamagedCar'ın karşılığı), 4 beton bariyer, 4 elektrik kutusu, 4 kepenk, 2 yangın merdiveni (arka plan binaları). Yerleşim merkeze göre simetrik (arka plan hariç; araba lastik yığınına değmesin diye ~0,8 m kaydırıldı).
- **Oynanış değişikliği:** örtülü araba ve bariyerler yeni siperdir (mermi geçmez). Yerleri `make_layout.py`'de; beğenilmezse konuşalım.
- Nasıl test edildi: Play Mode'da bot maçı (hata yok, bot ~430 m dolaştı, yeni parçalarda takılmadı), çarpışma kutuları başka parçalarla çakışmıyor, gece ekran görüntüleri kontrol edildi, Windows build başarılı.
- Test edilmedi: LAN; FPS ölçümü.
- Not: dal `antigravity/darkroom-35mm` (PR #13) üstüne kurulu; önce o birleşmeli.

### 2026-12-18 — Antigravity — DARKROOM 35mm (Kit A) Sanat Yönü, Negatif Flaş, 35mm SLR HUD ve Revizyonlar
- Yapılan:
  - **Gümüş-Jelatin Monokrom PBR & Işık Renk Sızması (`Darkroom35mmBuilder.cs`, `Assets/Art/Textures/Arena/Darkroom/`, `DarkroomEffect.cs`):** Tüm 13 Arena materyali orijinal normal/metal/pürüzlülük haritaları korunarak Tri-X gümüş-jelatin monokrom PBR dokulara geçirildi; orijinal 2K PBR silahlar ve asker korundu. URP `DarkroomEffect` (priority 50, NVG 100'ün altında) 35mm film greni, filmik kontrast, optik vinyet ve halation bloom ekler; nötr ışıklar siyah-beyaz fotoğraf gibi görünürken yalnızca kırmızı işaret fişeği (`#E01E28`) ve sıcak tungsten fener (`#FFE4B5`) kimyasal renk sızdırır.
  - **Film Negatifi Flaş Yanığı (`DarkroomNegativeBurn.shader`, `GameManager.Match.cs`, `GameUIManager.Night.cs`):** Flaşa bakıldığında patlama anındaki canlı kare yakalanıp yanık kenarlı ters çevrilmiş 35mm fotoğraf negatifi olarak ekrana kazınır ve yavaşça solar (yan/arka bakışta `dot <= 0.15` körlük yine 0).
  - **Gerçek Kesinti Karanlığı & Kırpılan Fener (`ArenaLightingController.cs`, `WeaponSystem.cs`, `HumanCharacter.cs`, `FlashlightCone.cs`, `VolumetricBeam.shader`):** Elektrik kesintisinde arena zifiri karanlığa düşer (fener/NVG/fişek zorunlu); 1. şahısta yapay 3B koni yok (gerçek gölgeli sıcak tungsten `SpotLight`), 3. şahısta 24 ışınla kutu/duvar yüzeyinde kırpılan + derinlik yumuşatmalı sıcak tungsten sis ışını var.
  - **Revize Tutuşlar & Fişek Temizliği (`HumanCharacter.cs`, `WeaponSystem.cs`, `ThrowableUtility.cs`):** Omuza oturan 3. şahıs AK-47 ve çift elli Deagle tutuşları, revize 1. şahıs kadraj + yalnızca silaha uygulanan ağırlık/sway ve tur başında `FlareLight` + `FlareGlow` + döngü sesinin eksiksiz temizlenmesi.
  - **35mm SLR Kamera Vizörü HUD (`GameUIManager.{Kit,Hud,Night}.cs`):** Köşe odak çerçeveleri, üstte kadraj/enstantane kadranı tarzı yuvarlak `0:45` sayaç, sol kenarda NVG pilini gösteren analog pozometre ibresi ve minimalist karanlık oda can/mermi kutuları.
- Nasıl test edildi: Unity 6000.7.0f1 Play Mode 1920×1080 bileşik ekran görüntüleriyle (monokrom arena + kırmızı fişek sızması + SLR HUD, 35mm negatif flaş yanığı, kesinti fener kapalı/açık, kimyasal yeşil NVG) doğrulandı; temiz batchmode derleme `EXIT=0`.
- Bilinen sorunlar: Yok.
- Sıradaki adım: İki bilgisayarlı LAN testi ve PR birleştirmesi.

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
