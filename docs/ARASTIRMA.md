# GitHub araştırması (Aralık 2026)

Taksi oyunu için gereken parçalar (araç fiziği, iç/dış kamera, trafik, şehir üretimi, model, bulut build)
GitHub'da arandı. Eski Unity sürümleri (2018-2019) için yazılmış büyük paketleri Unity 6'ya taşımak yerine,
fikirleri alınıp oyuna özel, test edilebilir kendi sistemlerimiz yazıldı. Kullanılan / incelenen repolar:

| Repo | Ne işe yarar | Karar |
|---|---|---|
| [KenneyNL/Starter-Kit-City-Builder](https://github.com/KenneyNL/Starter-Kit-City-Builder) | CC0 şehir modelleri (bina, ağaç, yol) | **Kullanıldı**: 7 model `Tools/baker/kenney.py` ile dönüştürüldü |
| [KenneyNL/Starter-Kit-Racing](https://github.com/KenneyNL/Starter-Kit-Racing) | CC0 kamyonet/yarış modelleri | İncelendi; oyuncak oranlı olduğu için araçlar prosedürel yapıldı |
| [JustInvoke/Randomation-Vehicle-Physics](https://github.com/JustInvoke/Randomation-Vehicle-Physics) | Yarı gerçekçi araç fiziği (açık kaynak, Unity 5.6–2019) | Fikir: kayma, sürüş yardımı. Kod taşınmadı (eski API) |
| [SergeyMakeev/ArcadeCarPhysics](https://github.com/SergeyMakeev/ArcadeCarPhysics) | Arcade araç simülasyonu | Fikir: denge çubuğu (anti-roll), stabilizasyon → `CarController` |
| [adrenak/Tork](https://github.com/adrenak/Tork) | Arcade araç sistemi | İncelendi |
| [tlabaltoh/tlabvehiclephysics](https://github.com/tlabaltoh/tlabvehiclephysics) | Pacejka lastik, POV/takip kamerası (MIT) | Fikir: iç/dış kamera geçişi |
| [Unity-Technologies/VehicleTools](https://github.com/Unity-Technologies/VehicleTools) | Unity'nin WheelCollider araçları | Fizik WheelCollider üzerine kuruldu |
| [mchrbn/unity-traffic-simulation](https://github.com/mchrbn/unity-traffic-simulation) | Waypoint tabanlı basit trafik | Fikir: şerit + kavşak + ışık; prosedürel şehre uysun diye `TrafficManager` yazıldı |
| [tetreum/carroamer](https://github.com/tetreum/carroamer) | Açık dünya araba, NPC, yolcu/paket görevleri | Oynanış referansı |
| [gregoryneal/Cigen](https://github.com/gregoryneal/Cigen), [LEChaney/ProceduralCitiesUnity](https://github.com/LEChaney/ProceduralCitiesUnity), [Mysterius/City-Generator](https://github.com/Mysterius/City-Generator) | Prosedürel şehir | Fikir: ızgara + parsel → `CityLayout` (Core, test edilebilir) |
| [embeddedt/RoadArchitect](https://github.com/embeddedt/RoadArchitect) | Editörde yol aracı | Çalışma anında şehir ürettiğimiz için kullanılmadı |
| [game-ci/unity-builder](https://github.com/game-ci/unity-builder), unity-test-runner | Bulutta Unity build | **Kullanılıyor** (APK + testler) |
| awesome-gamedev-agent-skills, Claude-Code-Game-Studios | Claude için Unity becerileri / ajanlar | **Entegre** (`.claude/`) |

Aday (ileride):
- **Kenney Car Kit** (CC0, içinde taksi var) GitHub'da değil, kenney.nl'de; istenirse CI içinde indirilip eklenebilir.
- **Cesium for Unity / OpenStreetMap**: gerçek il haritaları için. Mobilde ağır, sonraki fazlarda değerlendirilecek.
