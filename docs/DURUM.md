# Proje durumu

## v0.1 — İlk oynanabilir sürüm (2026-12-14)

### Tamamlanan
- Prosedürel şehir (5 il, deterministik): ızgara yol ağı (sokak 2 şerit, cadde 4 şerit), yaya geçitleri, dur çizgileri,
  kaldırımlar, parseller, Türk apartmanları / kuleler / evler / Kenney binaları, park, meydan (cami / saat kulesi),
  sahil şehirlerinde rıhtım + deniz, şehir dışı evler/ağaçlar, dünya sınırı.
- Araçlar: 8 prosedürel model (6 taksi + SUV, dolmuş), far/stop/sinyal/geri vites lambaları, göçük (mesh deformasyonu).
- Fizik: WheelCollider, otomatik vites, hıza duyarlı direksiyon, denge çubukları, el freni kayması, çekiş kontrolü,
  savrulma sönümleme, devrilince kurtarma.
- Kameralar: dış takip, **iç kokpit** (direksiyon, ibreler, taksimetre, GPS ekranı, dikiz aynası, parmakla bakış), kaput, uzak.
- Yolcular: yol kenarında el sallayan yolcular, biniş/iniş animasyonu, 5 yolcu tipi, A* GPS rotası, taksimetre,
  memnuniyet, bahşiş, yıldız, acele bonusu, kızan yolcunun inmesi.
- Ekonomi: garaj (araç al/seç, 6 yükseltme, il aç/git), tamirhane, benzinlik/şarj, çekici, seyyar yakıt, kayıt.
- Trafik: şerit takibi, ışıklı kavşaklar, ışıksız kavşakta doluluk kontrolü, sinyal ve fren lambaları, çarpınca dörtlüler.
- Yayalar: kaldırımda yürüyüş, araç yaklaşınca kaçma (çarpışma yok).
- Gece-gündüz, sokak lambası ışık havuzları, pencere ışıkları, far spot ışığı.
- Mini harita (dönen, rota çizgili), büyük harita, HUD, ana menü, ayarlar (kalite, direksiyon tipi, ses, hassasiyet).
- CI: Core testleri (lisanssız), proje kontrolü, Unity EditMode testleri, Android APK + "son-surum" Release.

### Bilinen eksikler
- Cihazda henüz denenmedi (ilk APK bu sürümle çıkıyor).
- Yapay zekâ araçları sola dönüşte karşı yönden geleni beklemiyor (nadiren iç içe geçebilir).
- Yayalar karşıya geçmiyor; trafik cezası/radar yok.
- Sesler sentez; müzik yok.

### Sonraki adım önerileri
Cihaz testine göre sürüş hissi ayarı, yaya geçitlerinde karşıya geçen yayalar, radar/ceza, Kenney Car Kit
taksi modeli, gerçek il haritaları (OSM), günlük görevler ve sıralama.
