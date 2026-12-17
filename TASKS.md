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
- [ ] 3D modeller: `SM_FloodlightTower`, `SM_RoadFlare`, `SM_Flashbang`, `SM_Decoy`, `SM_Karambit`, `SM_GeneratorBox` (kod şu an geçici şekiller kullanıyor).

## Devir Notları (en yeni üstte)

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
