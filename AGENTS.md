# AGENTS.md — Tüm Yapay Zekâ Asistanları İçin Ortak Kurallar

Bu dosya **Claude Code** ve **Google Antigravity** (ve projeye katılacak diğer ajanlar) için tek kural kaynağıdır.
`CLAUDE.md` ve `GEMINI.md` sadece bu dosyaya yönlendirir — kuralları **yalnızca burada** güncelle.

## 1. Önce Oku
1. `SHADOW_DUEL_PLAN.md` — oyun tasarımı, yol haritası, isim/ölçek sözleşmesi (**single source of truth**).
2. `TASKS.md` — şu an kim neyi yapıyor, hangi dosyalar kilitli, son devir notları.

Plan ile bu dosya çelişirse oyun tasarımı konusunda `SHADOW_DUEL_PLAN.md`, çalışma düzeni konusunda bu dosya geçerlidir.

## 2. Proje Özeti
- **Motor:** Unity 6.7 LTS (`6000.7.0f1`), URP, Input System.
- **Kod:** `Assets/Scripts/` (oyun), `Assets/Editor/` (editör araçları).
- **Sanat:** `Assets/Art/`, `Assets/Resources/` (FBX, PBR doku, `.wav`). Blender kaynakları `Art/`.
- Büyük sınıflar `partial` dosyalara bölünür: `GameUIManager.{Hud,Menu,Kit,Night}.cs`, `ProceduralAudio.{Night,Recorded}.cs`, `GameManager.Match.cs`. Yeni özellik eklerken bu düzeni sürdür.

## 3. Değiştirilemez Kurallar
- Deprecated Unity API kullanma (`FindObjectOfType`, `FindObjectsSortMode` vb.) → `FindFirstObjectByType` / `FindAnyObjectByType`.
- Kameraya **head-bob / strafe roll / yürüme sarsıntısı ekleme**. Rekabetçi sabit kamera korunur.
- Yeni 2K PBR silah modellerinin üstüne koddan düz materyal (`ApplyWeaponMaterial`) sürme.
- `SHADOW_DUEL_PLAN.md` §5'teki dosya yolları, kemik ve alt parça isimleri **birebir** korunur.
- LAN senkronu gereken her yeni özellik `NetPacket` / `LanNetworkManager.cs` üzerinden senkronlanır; sadece yerelde çalışan özellik "bitti" sayılmaz.
- `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `*.csproj`, `*.sln` commit edilmez.
- Yeni bir asset eklerken `.meta` dosyasını da commit et.

## 4. Ajanlar Arası Çalışma Protokolü
1. **Göreve başlamadan:** `TASKS.md`'de görevi kendi adına al ve dokunacağın dosyaları "Kilitli Dosyalar" tablosuna yaz. Başka ajanın kilitlediği dosyayı **düzenleme**; gerekiyorsa TASKS.md'ye not bırak.
2. **Branch:** Her ajan kendi branch'inde çalışır: `claude/<konu>`, `antigravity/<konu>`. Sanat işleri mevcut düzende `art/<konu>`. `main`'e doğrudan commit yok; PR ile birleşir.
3. **Küçük ve sık commit.** Commit mesajı: `[claude] ...` veya `[antigravity] ...` önekiyle.
4. **Sahne ve prefab dosyaları** (`*.unity`, `*.prefab`, `ProjectSettings/*.asset`) YAML'dır ve kötü birleşir: aynı anda yalnızca **bir** ajan düzenler; mümkünse sahne değişikliklerini `Assets/Editor/*Builder.cs` gibi editör scriptleriyle yap.
5. **Görev bitince:** kilitleri kaldır, TASKS.md'ye kısa devir notu yaz (ne yapıldı, nasıl test edildi, sıradaki adım kimde).
6. Diğer ajanın kodunu incelemen istenirse: düzeltmeyi doğrudan yapmak yerine önce bulguları TASKS.md'ye veya PR yorumuna yaz.

## 5. Doğrulama
- Projede otomatik test yok. Değişiklikten sonra en azından: Unity Editor'de **derleme hatası olmadığını** (Console) ve ilgili özelliği Play Mode'da kontrol et.
- Unity Editor açıkken batchmode derleme çalıştırma (proje kilitlidir); kullanıcıdan Console çıktısını iste veya `Logs/` / `Editor.log` dosyasını oku.
- Doğrulayamadığın bir şeyi "test edildi" diye raporlama.

## 6. Önerilen Rol Dağılımı
| Alan | Öncelikli Ajan |
|---|---|
| Çok dosyalı C# refactor, ağ (LAN) senkronu, BotAI, maç döngüsü | Claude |
| HUD/menü görsel iterasyonu, tarayıcı/görsel kontrol gerektiren işler | Antigravity |
| Blender / 3D sanat (`art/*` branch'leri) | Görevi TASKS.md'de alan ajan |
| Kod incelemesi | Kodu yazmayan diğer ajan |
