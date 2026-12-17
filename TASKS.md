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
- [ ] LAN testi (iki bilgisayar): fener, kırılma, ekipman, süre bitişi, tekrar oyna paketleri.
- [ ] Gece HUD'unun görsel kontrolü (sayaç, ekipman satırı, maç sonu ekranı, gece görüşü) — Antigravity'ye uygun.
- [ ] İsteğe bağlı gece arena detayları (kırmızı uyarı lambaları, duvar lambaları, metal variller) — SHADOW_DUEL_PLAN.md Aşama 3 sanat.
- [ ] Gerçek kayıtlı sesler: `flashlight_01`, `flare_01`, `flashbang_01` (şu an prosedürel; lisans notu `Art/Source/README.md`'ye).

## Devir Notları (en yeni üstte)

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
