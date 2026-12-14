# TAKSİ USTASI — Claude çalışma kuralları

Mehmet Ali'nin Unity mobil taksi oyunu (Android). Durum: `docs/DURUM.md`, araştırma: `docs/ARASTIRMA.md`.

## İletişim ve iş akışı
- Kullanıcıyla her zaman **Türkçe** konuş.
- Pull request açma, PR inceleme/merge isteme. İşi bitir, kontrol et, doğrudan `main`'e commit + push et.
- Kullanıcı telefondan takip eder: raporlar kısa olsun (yapılanlar, test, bilinen eksikler, sonraki hedef).
- Her aşamada `docs/DURUM.md` ve gerekirse `README.md` güncellenir.

## Teknik çerçeve
- Unity **6000.3.29f1**, Built-in RP, klasik Input Manager, uGUI, IL2CPP ARM64, Linear renk uzayı.
- Assembly'ler: `Taksi.Core` (saf C#, `noEngineReferences`), `Taksi.Runtime`, `Taksi.Editor`, `Taksi.Tests.EditMode`.
- Sahne/prefab yok: `GameBootstrap` → `GameManager` her şeyi koddan kurar.
- Modeller `Tools/baker/` (Python) ile üretilir → `Resources/Taksi/{cars,city}.bytes` (TKM3 formatı,
  `ModelLibrary` okur). Model değişince bake'i yeniden çalıştır ve .bytes'ı commit et.
- İnsanlar: `Tools/baker/humans.py` (Quaternius CC0 kaynakları `Tools/baker/kaynak/quaternius/`) →
  `Resources/Taksi/humans.bytes` (TKH1: 22 kemik, gövde/kıyafet ağları, 30 fps klipler) + `Textures/people_atlas_{erkek,kadin}.png`
  (doğrusal ayrıntı*0.5, sRGB kodlu). Çalışma anında `HumanLibrary` / `Person` (klip oynatıcı) / `PersonFactory`.
  Bake: `python3 -I Tools/baker/bake.py --kenney <Starter-Kit-City-Builder/models>`.
- Araç içi ölçüler `Tools/baker/cabin.py`'de (insan ölçeği, kalça-taban yüksekliği, direksiyon mesafesi): oturma klipleri
  bir kez pişer, tüm araçların koltuk/tavan/direksiyonu bu sayılara göre kurulur. Değiştirirsen bake + duman testindeki
  kabin ölçümü (`[Duman] Yolcu saç üstü...`, `Şoför bilek-simit...`) yeşil kalmalı.
- Malzemeler `MaterialLibrary` (shader'lar `Resources/Taksi/Shaders`, `Shader.Find` kullanma).
  `Taksi/Lit` köşe kanalları: COLOR (albedo + pürüzsüzlük), UV2 (boya, metal, ışık, gece ışığı), UV3 (ışık rengi + grup).
- Unity 6 API: `linearVelocity`, `linearDamping`, `PhysicsMaterial`, `FindAnyObjectByType`.
- Her MonoBehaviour kendi adını taşıyan dosyada (CI'daki proje kontrolü bunu denetler).
- Kayıt: `SaveData` (JsonUtility, public alanlar). Yeni alan → `SaveMigrator`.

## Doğrulama (bulutta Unity editörü yok)
1. `dotnet test ci/CoreTests/CoreTests.csproj` (CI'da otomatik).
2. `python3 .claude/skills/unity-csharp-scripting/scripts/check_unity_project.py . --max-issues 0`
3. Unity derlemesi + EditMode + PlayMode duman testi + APK: GitHub Actions (`.github/workflows/ci.yml`), lisans secret'larıyla.
   Duman testinin ekran görüntüleri `ci-ekran` dalına itilir: `git fetch origin +refs/heads/ci-ekran:refs/remotes/origin/ci-ekran`.
   Dal üzerinde denemek için: `gh workflow run ci.yml --ref <dal>`.
4. Model görünümü: baker çıktısı Python yazılımsal render ile önizlenebilir (Tools/baker).

## Kalite kuralları
Sahte/işlevsiz buton yok, derlenmeyen kod yok, placeholder'ı bitmiş gibi sunma, performansı (düşük-orta Android) gözet.
