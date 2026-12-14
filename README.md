# TAKSİ USTASI

Unity ile yapılan **açık dünya taksi oyunu** (Android). Türkiye'nin şehirlerinde sarı taksinle yol kenarında
el sallayan yolcuları al, GPS ile gitmek istedikleri yere götür, taksimetre ücretini ve bahşişi topla.
Parayla yeni taksiler al, motoru/freni/lastiği yükselt, tamirhanede hasarı onar, benzinlikte depoyu doldur,
yeni illerin kilidini aç.

- Güncel durum: [docs/DURUM.md](docs/DURUM.md) · GitHub araştırması: [docs/ARASTIRMA.md](docs/ARASTIRMA.md) · Claude kuralları: [CLAUDE.md](CLAUDE.md)

## APK'yı telefona kurmak
Her `main` push'unda GitHub Actions APK üretir:
- **Kolay yol:** depo → **Releases → "Taksi Ustası (son sürüm)"** → `TaksiUstasi.apk` (telefondan indir, kur).
- Alternatif: Actions → son başarılı çalışma → **TaksiUstasi-Android** artifact'ı.

## Oynanış
| Telefon | Klavye | İşlev |
|---|---|---|
| Sol alttaki ◀ ▶ | A / D, oklar | Direksiyon (ayarlardan **Eğim** seçilebilir) |
| GAZ / FREN pedalları | W / S | Gaz, fren; durunca FREN'e basılı tut: geri vites |
| EL FRENİ | Boşluk | Kaydırma, sert dönüş |
| KAMERA | C | Dış takip → **iç kokpit** → kaput → uzak kamera |
| Ekranın ortasını sürükle | — | Kokpitte etrafa / arkaya bak |
| KORNA / FAR | H / L | Korna, farlar (gece otomatik yanar) |
| Sarı eylem butonu | E | GARAJ, TAMİRHANE, YAKIT AL, KURTAR, ÇEKİCİ |
| Haritaya dokun | M | Mini haritayı büyüt |

**Döngü:** Haritadaki yeşil noktalar = yolcu. Yanında dur → biner (dörtlüler yanar) → yeşil ışın = hedef.
Hız sınırı (sokak 50, cadde 70), kaza ve kaldırım memnuniyeti düşürür; memnun yolcu bahşiş verir.
Yolcu tipleri: normal, **acelesi var** (süre bonusu), **turist** (cömert), **yaşlı** (sert sürüşü sevmez), **iş insanı**.

## İçerik (v0.1)
- 5 il: **Trabzon (61)** → Antalya (07) → İzmir (35) → Ankara (06) → İstanbul (34); her biri farklı plan, sahil,
  mahalle/cadde adları, cami ya da saat kulesi meydanı, ücret çarpanı. Plaka ile uyumlu taksi plakası (ör. `61 T 4821`).
- 6 taksi: Serçe (hatchback), Martı (klasik sedan), Pelikan (panelvan), Atmaca (spor), Şimşek EV (elektrikli), Albatros (premium).
- 6 yükseltme: motor, fren, lastik, süspansiyon, konfor (bahşiş), yakıt deposu.
- Tamirhane (göçükler gövdede görünür), benzinlik/şarj, arıza → çekici, yakıt bitince seyyar yakıt.
- Yapay zekâ trafiği (şerit takibi, trafik ışıkları, kavşak önceliği, sinyal/fren lambaları), yürüyen yayalar.
- Gece-gündüz döngüsü: gece pencereler, sokak lambaları, farlar ve taksi tepe lambası yanar.
- Kokpit: dönen direksiyon, hız/devir ibreleri, kırmızı taksimetre ekranı, GPS ekranı, çalışan dikiz aynası.
- Kodla sentezlenen sesler (motor devri, korna, lastik, çarpışma, kasa).

## Grafikler nasıl yapılıyor? (kutu yok)
- Araçlar, binalar, sokak eşyaları ve yayalar `Tools/baker/` içindeki Python üreticisiyle **prosedürel** modellenir:
  kesitlerden örülmüş yuvarlak araç gövdesi, gövdeye oturan far/stop/ızgara, dama şeritli kapılar, jantlı tekerlekler,
  tam kokpit; balkonlu Türk apartmanları, güneş enerjili çatılar, cami, saat kulesi, benzinlik, garaj, tamirhane.
- Kenney'nin CC0 şehir modelleri (Starter Kit City Builder) dönüştürülüp eklendi.
- Çıktı `Assets/_Project/Resources/Taksi/*.bytes` dosyalarıdır; oyun bunları çalışma anında mesh'e çevirir
  ve bloklar halinde birleştirir (az draw call). Modelleri değiştirmek için:
  ```
  python3 Tools/baker/bake.py --kenney <Starter-Kit-City-Builder>/models
  ```

## Proje yapısı
```
Assets/_Project/
  Scripts/Core/      saf C#: şehir planı, yol grafiği + A* GPS, ekonomi, yolculuk, kayıt (Unity'siz test edilir)
  Scripts/Runtime/   dünya kurulumu, araç fiziği, trafik, yayalar, yolcular, kamera, arayüz
  Scripts/Editor/    sahne/ayar hazırlama + Android build
  Resources/Taksi/   model kütüphaneleri (.bytes), shader'lar, doku
  Tests/EditMode/    NUnit testleri
  Tests/PlayMode/    duman testi: oyunu açar, sürer, yolcu alıp bırakır, ekran görüntüsü çeker (CI → ci-ekran dalı)
Tools/baker/         prosedürel model üreticisi (Python + numpy)
ci/CoreTests/        Core'u Unity lisansı olmadan derleyen/test eden .NET projesi
.claude/             Unity becerileri ve oyun stüdyosu ajanları (Claude için)
```

## Bilgisayarda açmak
1. Unity Hub → Unity **6000.3.29f1** (Android Build Support ile).
2. Hub → Add → bu klasör. İlk açılışta `Main.unity` ve ayarlar otomatik hazırlanır (elle: **Taksi → Projeyi Hazırla**).
3. Play. APK: **Taksi → Android APK Build**.

## Lisanslar ve teşekkür
- Kod: bu depo. Şehir modellerinin bir kısmı: [Kenney](https://kenney.nl) — Starter Kit City Builder (CC0).
- İnsanlar ve hareketleri: [Quaternius](https://quaternius.com) — Universal Base Characters ve Universal Animation Library (CC0). Kaynaklar: `Tools/baker/kaynak/quaternius/`.
- `.claude/skills`: awesome-gamedev-agent-skills (Apache-2.0), `.claude/agents`: Claude-Code-Game-Studios (MIT).
