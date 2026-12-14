# Proje durumu

## v0.2 — Gerçek insanlar, kapı açıp binme, şoför kariyeri (2026-12-14)

### Tamamlanan
- **Gerçekçi insanlar**: Quaternius'un CC0 "Universal Base Characters" gövdeleri (tek parça deri, eklem yok,
  dokulu yüz, gerçek gözler, saç) + "Universal Animation Library" hareket klipleri (yürüme, koşma, el sallama,
  oturma/kalkma, sürüş, konuşma, kapı açma...). `Tools/baker/humans.py` klipleri bu iskelete aktarır (retarget),
  4 kemik ağırlıklı yumuşak deformasyon, kısa/uzun kollu kıyafet (kalınlıklı kol/paça), kişiye özel ten/saç/kıyafet
  renkleri. Klipler arası yumuşak geçiş, yürüyüşte ayak kaymasın diye hız eşleme, uzaktakiler seyrek güncellenir.
- **Binme/inme**: yolcu kapıya yürür, kapıyı açar (kapı menteşede döner, ayrı model), sırtını koltuğa verip oturur,
  bacaklarını içeri alır, kapı kapanır ("küt" sesi). İnerken tersi; aynı kişi binasına yürür.
- **Taksinin camı yarı saydam**: içerideki şoför ve yolcu dışarıdan görünür; yolcu konuşurken el-kol hareketi yapar.
- **Araç içi oturuş gerçek ölçülerde** (`Tools/baker/cabin.py`): insanlar gerçek boyda (erkek ~1.74 m, kadın ~1.63 m),
  taban ve koltuklar alçaldı (gövde alt çizgisi 8 cm indi), arka koltuk her araçta yolcunun başı tavan döşemesinin
  altında kalacak yükseklikte, ayaklar halıda (bacaklar IK ile). Şoför koltuğa yaslı, ayakları pedallar tarafında,
  **elleri direksiyonda** (çalışma anında kol IK'sı; simit dönünce eller de döner, tam kilitte ±85°'de kalır).
  Direksiyon sürücüye 45 cm'ye geldi, göstergeler simidin üstünden okunuyor; ayak boşluğu ön panelle kapalı.
  Duman testi her çalıştırmada yolcunun saç üstü < tavan, ayak bileği > taban ve şoför bileği-simit < 9 cm olduğunu ölçer.
- **Konuşma sesleri**: yolcu repliklerinde metnin ünlülerini izleyen sentez konuşma (kişiye göre sabit ses tonu).
- **Simülasyon RPG**: şoför seviyesi/tecrübe, 5 yetenek (Sohbet, Yol Bilgisi, Ekonomik Sürüş, Dayanıklılık, Usta Şoför),
  yorgunluk (garajda DİNLEN), günlük görevler (oyun günü değişince yenilenir), kırmızı ışık cezası + ceza puanı,
  yolcu sohbetleri (3 cevap seçeneği, memnuniyeti etkiler). Garajda yeni "ŞOFÖR" sekmesi.
- **Trafik düzeltmeleri**: kavşakta karşılıklı kilitlenme giderildi (önce giren geçer, ışıkta bekleyen dönen aracı
  durdurmaz, kilitlenen araç geçer) → yeşilde trafik akıyor; görünür araçlar artık yok olmuyor/gözün önünde
  belirmiyor; çarpışmada taksinin havaya fırlaması giderildi (çarpıştırıcı hizası + sınırlı itme).
- **Görüntü**: sinematik ton eşleme (ACES), renk ayarı, vinyet; yüksek kalitede gece parlaması (bloom).

### Bilinen eksikler
- İnsan modelleri ~9-11 bin köşe: yaya sayısı kaliteye göre 6/12/18. Uzak mesafe için LOD yok (sıradaki iş).
- Trafik araçlarında sürücü yok; yayalar karşıdan karşıya geçmiyor.
- Kapı yalnızca sağ arka (yolcu kapısı) açılıyor.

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
- **PlayMode duman testi** (CI'da gerçek Unity oynanışı): oyun açılır, taksi gaza basınca ~46 km/s'e çıkar,
  kokpit ve arka bakış çalışır, yolcu biner, hedefe bırakılınca para artar (ör. 750 → 896 TL), gece modu,
  garaj menüsü ve 5 ilin kurulumu (her biri < 1 sn) denenir; hata/istisna sayısı 0 olmalı.
  Ekran görüntüleri her çalıştırmada `ci-ekran` dalına konur (telefondan da bakılabilir).

### Bilinen eksikler
- Gerçek telefonda henüz denenmedi (APK CI'da derleniyor; oynanış CI'daki duman testinde doğrulandı).
- Yapay zekâ araçları sola dönüşte karşı yönden geleni beklemiyor (nadiren iç içe geçebilir).
- Yayalar karşıya geçmiyor; trafik cezası/radar yok.
- Sesler sentez; müzik yok.

### Sonraki adım önerileri
Cihaz testine göre sürüş hissi ayarı, yaya geçitlerinde karşıya geçen yayalar, radar/ceza, Kenney Car Kit
taksi modeli, gerçek il haritaları (OSM), günlük görevler ve sıralama.
