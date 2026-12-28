# GÖLGE DÜELLOSU (SHADOW DUEL) — Master Tasarım & Teknik Plan

> **Proje:** Unity 6.7 LTS (`6000.7.0f1`) URP — 1v1 Taktiksel Gece FPS  
> **Repo:** `https://github.com/AsemihG/1vs1-duello`  
> **Amaç:** Bu dosya, projede çalışan hem geliştiriciler hem de tüm yapay zekâ asistanları için **tek kaynak (single source of truth)** dokümanıdır. Kod tarafı ve 3D Sanat/Blender tarafı görevlerini bu plandaki isimlendirme, ölçek ve aşama sırasına göre yürütür.

---

## 1. Oyun Kimliği & Ana Konsept

**Gölge Düellosu (Shadow Duel)**, keskin CS2 silah hissini **gece karanlığı, ışık yönetimi ve akustik avcılık** ile birleştiren 1v1 taktiksel bir arena FPS oyunudur.

- **Ana Risk / Ödül Mekaniği:** Karanlıkta **fenerini (`T`) açarsan** rakibi net görürsün ama kendi yerini ve baktığın yönü ele verirsin. **Kapatırsan** gölgede saklanırsın ama rakibi 3D ayak sesi, engel arkası boğuk ses (*occlusion*), namlu alevi ve mermi izinden avlamak zorundasın.
- **Dinamik Işık Kontrolü:** Arenadaki projektörler ve araba farları **vurulup kırılabilir**; oyuncular haritanın istedikleri bölgesini karartıp pusu kurabilir.
- **Akıcı Tempo (Pusmayı Engelleme):** Harita zifiri %0 siyah değil, soğuk ay ışığı + hafif mavi-gri gece sisindedir. 45 sn round süresi, her 10 saniyede bir 5 sn süren, neredeyse zifiri karanlık elektrik kesintisi (*Blackout*) ve son 15 saniyede sonar radar taraması ile pasif bekleme engellenir.

---

## 2. Mevcut Durum (Tamamlanan Altyapı)

Aşağıdaki sistemler projede **çalışır durumdadır** — yeni geliştirme yaparken bunları bozma:

- **Silahlar & Gunplay (`WeaponSystem.cs`):** AK-47, Tabanca, Karambit (`1/2/3`), öğrenilebilir sabit sprey deseni, hareket/hava sekmesi, counter-strafe frenleme, silah ağırlığına göre yürüme hızı, silah çekme süresi & animasyonu, `G` ile silah atma / `E` ile yerden alma, `F` Karambit inceleme, arkadan bıçak (*Backstab = 100*, önden sağ tık `65`, sol tık `40`), duvardan/tahta kutudan %25 wallbang, 3D fiziksel boş kovan + yüzey sesi, yüzeye özel vuruş VFX (kıvılcım/kıymık/toz/cam), organik kan sıçraması + arka duvar kan izi + kafa vuruşu kask kıvılcımı, AK-47 seri atış sonrası namlu dumanı.
- **Hareket & Fizik (`PlayerController.cs`):** Rock-steady rekabetçi FPS kamerası (**yürürken kamera sallantısı/head-bob KESİNLİKLE EKLENMEYECEK**), CS2 tagging (mermi yiyince 0.32 sn yavaşlama), Aim Punch, Source/CS2 Air-Strafe, eğilme kumaş hışırtısı, iniş tozu.
- **Ses (`ProceduralAudio.cs`, `ProceduralAudio.Recorded.cs`):** 48 adet kayıtlı `.wav` (`Assets/Resources/Audio/`), 3D konumsal ses, engel arkası boğuklaşma (*Audio Occlusion — Low-Pass Filter*), Bullet Whiz (yakından geçen mermi vızıltısı), 3D şarjör/silah çekme/iniş ipuçları, kill onay sesi.
- **Arayüz (`GameUIManager*.cs`):** Modüler UI (`.Kit`, `.Menu`, `.Hud`), CS2 renkli & simgeli sağ üst killfeed (silah, zıplama, wallbang, kafa), round sonu hasar raporu, hasar yönü göstergesi, kill rozeti, minimal radar, TAB skor tablosu, Follow Recoil nişangâh ayarı.
- **Çok Oyunculu & Bot (`GameManager.cs`, `LanNetworkManager.cs`, `BotAI.cs`):** TCP 7777 LAN 1v1 + 3 zorluk seviyeli Bot AI + rigged 3D asker (`HumanCharacter.cs`, two-bone IK, ragdoll ölüm, silah düşürme).

---

## 3. Görev Dağılımı (Kod vs. 3D Sanat / Blender)

### A. Kod & Oynanış Tarafı (`Assets/Scripts/`)
Unity C# mekanikleri, ışıklandırma kontrolü, ağ senkronizasyonu (LAN), bot yapay zekâsı, HUD ve ses mantığı.

### B. 3D Sanat, Blender & Ses Tarafı (`Assets/Resources/`, `Assets/Art/`)
3D modeller (`.fbx`), 2K PBR dokular (`URP Lit` uyumlu), animasyon/poz revizeleri ve sahne çevre objeleri (`Arena.unity`).

> **Önemli Kural (Tüm AI Asistanlar İçin):**
> - Unity sürümü **Unity 6.7 LTS (`6000.7.0f1`) URP**. Deprecated API (`FindObjectOfType`, `FindObjectsSortMode` vb.) kullanma.
> - Yeni 2K PBR silah modellerinin üstüne koddan düz materyal (`ApplyWeaponMaterial`) sürme (sadece `SM_Karambit` geçici Black Laminate kaplaması yeni `.fbx` gelince kaldırılacak).
> - Kameraya yürüyüş sarsıntısı (head-bob / strafe roll) ekleme; kullanıcı sabit rekabetçi kamera istiyor.

---

## 4. Aşamalı Geliştirme Yol Haritası

### Aşama 1 — Çekirdek Gece Deneyimi (Öncelikli)
**Kod Görevleri:**
- [x] **Gece / Gündüz Modu Sistemi (`ArenaLightingController.cs` + `GameSettingsData.cs`):**
  - Varsayılan mod: **Gölge Düellosu (Gece)** — soğuk ay ışığı (düşük yoğunluklu yönlü ışık `#7B9BC4`), koyu lacivert-gece gökyüzü, hafif gece sisi (`RenderSettings.fog`, `#0C131F`), dengeli ortam ışığı (zifiri siyah değil, silüet okunabilir).
  - Menüde *"Gece (Gölge Düellosu) / Gündüz"* seçimi (gündüz haritası da korunur).
- [x] **Taktik Silah Feneri (`T` tuşu — `WeaponSystem.cs`, `HumanCharacter.cs`, `LanNetworkManager.cs`):**
  - AK-47 ve tabanca ucunda gerçekçi `Spot Light` (menzil ~24m, açı ~46°, yumuşak kenar).
  - Açma/kapama anında 3D duyulabilir metalik *"tık"* sesi (`PlayFlashlightToggle` / `PlayFlashlightToggleAt`).
  - Rakip feneri açtığında 3D karakterin silah ucunda gerçek spot ışığı + parlak lens parlaması görünür; doğrudan yüzüne tutulursa hafif ekran kamaşması (*glare*).
  - LAN paketi (`NetPacket.flashlight`) ile anlık senkronize.
- [x] **Vurulabilir Arena Projektörleri (`BreakableFloodlight.cs`):**
  - Arenanın 4 köşesinde yüksek aydınlatma noktası (mevcut `BreakableLight` mantığıyla uyumlu); mermi veya bıçak isabet edince kıvılcım + cam kırılma sesiyle söner ve o bölge karanlığa gömülür.
  - Round başında (`ArenaInfo.ResetBreakables()`) tüm ışıklar tekrar yanar.
- [x] **Geceye Uyarlanmış Namlu Işığı:** Gece modunda ateş anındaki `Point Light` menzili ve sıcak turuncu parlaklığı güçlendirilir (hem oyuncuda hem rakip ateşinde 3D namlu parlaması!).

**3D Sanat / Blender Görevleri (Aşama 1):**
- [x] **Eksik Kalan Silah:** `Assets/Resources/Weapons/SM_Karambit.fbx` — Black Laminate yüksek detaylı (~6k–12k üçgen, 2K PBR `MAT_Karambit`). *(Tamamlanınca `WeaponSystem.cs`'teki geçici prosedürel kaplama kaldırılacak.)*
- [x] **Arena Projektör Direği (Opsiyonel/Önerilen):** `Assets/Art/Models/Arena/SM_FloodlightTower.fbx` — metal direk + üstte ayrı vurulabilir `LampGlass` alt mesh'i (`BreakableLight` / `BreakableFloodlight` bağlanabilsin diye). *(Model gelene kadar kod tarafı geçici temiz direk/projektör oluşturur.)*

---

### Aşama 2 — Gece Taktik Ekipmanları (Utility)
**Kod Görevleri:**
- [x] **Kırmızı İşaret Fişeği / Road Flare (`4` tuşu):**
  - Fiziksel fırlatma (duvardan/kutudan seker), düştüğü yerde **12 saniye** boyunca titreşen parlak kırmızı `Point Light` + yükselen ince kırmızımsı duman + hafif yanma tıslama sesi.
  - LAN senkronlu (`type = "utility"`).
- [x] **Flashbang (`5` tuşu):**
  - 1.5 sn fitil, fiziksel sekme; patladığında bakış açısına göre tam/yarım beyaz körlük + kulak çınlaması + yavaş açılma. BotAI da kör olur (ateş edemez / şaşırır).
- [x] **Sahte Ses / Decoy (`6` tuşu):**
  - Fırlatıldığı noktada 3–4 sn boyunca sahte metalik tıkırtı / sahte ayak sesi çıkararak rakibin fenerini o yöne çekmeye yarar.
- [x] **Kırık Cam Tuzağı:** Kırılan araba camının düştüğü zeminde yürüyen oyuncu ekstra yüksek cam çıtırtısı çıkarır.

**3D Sanat / Blender Görevleri (Aşama 2):**
- [x] `Assets/Resources/Weapons/SM_RoadFlare.fbx` — Silindirik kırmızı taktik işaret fişeği (~1k–2k üçgen, 1K PBR).
- [x] `Assets/Resources/Weapons/SM_Flashbang.fbx` — Özgün tasarım taktik flashbang (gerçek bir modelin kopyası değil) (~2k–3k üçgen, 1K PBR).
- [x] `Assets/Resources/Weapons/SM_Decoy.fbx` — Küçük metalik ses bombası / decoy (~1k–2k üçgen, 1K PBR).

---

### Aşama 3 — Gerilim Döngüsü, Maç Formatı & Akıllı Gece Botu
**Kod Görevleri:**
- [x] **Rekabetçi Maç Döngüsü (`GameManager.cs`, `GameUIManager.Hud.cs`):**
  - 3 sn **Freeze Time** (hazırlık + geri sayım sesi).
  - **45 sn Round Süresi** sayacı (HUD üst bar altında).
  - **İlk 7'ye Ulaşan Kazanır (Bo13)** + 6. round sonunda taraf değişimi + **Maç Sonu İstatistik Ekranı** (K/D, HS%, Toplam Hasar, "Tekrar Oyna").
- [x] **Elektrik Kesintisi (Blackout Event):**
  - Roundun 10., 20., 30. ve 40. saniyelerinde sağlam projektörler 2 kez titreyip **5 saniyeliğine kapanır** (jeneratör kapanma sesi + derin sessizlik), sonra tekrar yanar.
  - Kesinti boyunca ay ışığı, ortam ışığı, gökyüzü ve araba farları da söner: harita **neredeyse zifiri karanlık** olur, tek ışık fener / fişek / namlu alevidir. Bot da karanlıkta daha az görür.
- [x] **Son 15 Saniye Sonar Taraması:**
  - Süre 15 saniyenin altına düşünce her 5 saniyede bir hafif sonar *"ping"* sesiyle iki oyuncunun da son konumu radarda 1.5 sn parlar (pusu kilitlenmesini önler).
- [x] **Akıllı Gece Botu (`BotAI.cs`):**
  - Karanlıkta oyuncunun fener ışığını, koşma/şarjör/decoy sesini algılayıp o yöne döner; gerektiğinde kendi fenerini açıp kapatır; flare/flashbang etkisine tepki verir.
- [x] **Kısa Bataryalı Gece Görüşü (`N` tuşu — Opsiyonel):**
  - 4 sn pil ömrü + yavaş şarj; yeşil NVG filtresi; açıkken rakip fener/flare/flash tutarsa şiddetli beyaz kamaşma!

**3D Sanat / Blender Görevleri (Aşama 3):**
- [x] `Assets/Art/Models/Arena/SM_GeneratorBox.fbx` — Arenanın kenarında duran endüstriyel elektrik jeneratörü / trafo kutusu (Blackout görsel atmosferi için).
- [x] Gece atmosferi için isteğe bağlı arena detayları (kırmızı uyarı lambaları, duvar lambaları, metal variller).

---

## 5. Teknik Uyumluluk Sözleşmesi (Kırılmaması Gereken İsimler)

Herhangi bir 3D model güncellenirken şu hiyerarşi ve isimler **birebir korunmalıdır**:

| Varlık | Dosya Yolu | Zorunlu Alt Parça / Kemik İsimleri | Boyut & Eksen |
|---|---|---|---|
| **Asker** | `Assets/Resources/Characters/SM_Soldier.fbx` | `Hips`, `Spine`, `Chest`, `Neck`, `Head`, `UpperArmL/R`, `ForearmL/R`, `HandL/R`, `ThighL/R`, `ShinL/R`, `FootL/R` | A-Pose, `1.80 m`, ayak `Y=0`, yüz `+Z` |
| **AK-47** | `Assets/Resources/Weapons/SM_AK47.fbx` | `MagGroup`, `BoltGroup` | `~1.04 m`, namlu `+Z`, `Scale=(1,1,1)` |
| **Tabanca** (dosya adı `SM_Deagle` korunur) | `Assets/Resources/Weapons/SM_Deagle.fbx` | `SlideGroup`, `MagGroup`, `Hammer` | `~0.24 m`, namlu `+Z`, `Scale=(1,1,1)` |
| **Karambit** | `Assets/Resources/Weapons/SM_Karambit.fbx` | Tek parça | `~0.27 m`, uç `+Z`, kıvrım `-Y`, halka `-Z` |
| **1. Şahıs Eller** | `Assets/Resources/Weapons/SM_FP_{AK,DG,KN}_{L,R}.fbx` | `MAT_FPHands`; kemikler `Hand`, `Fore`, `Index/Middle/Ring/Pinky/Thumb1-3`; sağ elde silahı taşıyan `S_Rig`, `S_Mag`, `S_Slide`; klipler `Reload`, `ReloadEmpty`, `Equip`, `Inspect` (bıçakta yalnızca son ikisi) | Silahla aynı pivot `(0,0,0)` |
| **Sesler** | `Assets/Resources/Audio/*.wav` | `ak_shot_01`, `deagle_shot_01`, `flashlight_01`, `flare_01`, `flashbang_01` vb. | 44.1 kHz, 16-bit **Mono** WAV |
