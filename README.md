# Dynamic Island Pro (Windows Masaüstü Uygulaması)

Özel simgeli, sistem tepsisi destekli, canlı tema ve boyut özelleştirmeli 7 sayfalı Windows Dynamic Island masaüstü uygulaması.

## Önizleme

| Kompakt Hap | Genişletilmiş Ana Ekran (Gece Kedisi) |
| :---: | :---: |
| ![Kompakt Hap](previews/01-collapsed-pill.png) | ![Genişletilmiş Ana Ekran](previews/02-expanded-home.png) |

### Tema & Özelleştirme Stüdyosu (Canlı Önizleme)
![Tema ve Özelleştirme Stüdyosu](previews/04-theme-studio.png)

### Özel Sağ Tık Menüsü
<p align="center">
  <img src="previews/03-context-menu.png" alt="Özel Sağ Tık Menüsü" width="460" />
</p>

## Kurulum & Çalıştırma

### 1. Hazır Sürüm (Önerilen — Kod/SDK Gerekmez)
* Sağ taraftaki **Releases** bölümünden en güncel `DynamicIslandPro.exe` dosyasını indirip çift tıklayarak doğrudan çalıştırabilirsiniz.

### 2. Kaynak Koddan Windows'a Kurulum (.NET 10 SDK ile)
* Bilgisayarınızda [.NET 10 SDK](https://dotnet.microsoft.com/download) kuruluysa `Island\Kur.bat` dosyasına çift tıklayın.
* Uygulamayı tek dosya olarak derleyip `%LocalAppData%\DynamicIsland` klasörüne kurar, Masaüstü & Başlat Menüsü kısayollarını ekler, Windows başlangıcına kaydeder ve başlatır.

### 3. Başka PC İçin Tam Bağımsız (Portable) EXE Üretme
* `.NET 10` yüklü olmayan bilgisayarlarda bile çalışacak tek dosya EXE üretmek için `Island\Bagimsiz-Exe-Olustur.bat` dosyasını çalıştırabilirsiniz (`App-Portable\DynamicIslandPro.exe`).

### Kaldırma
* Windows **Ayarlar > Yüklü Uygulamalar** üzerinden veya `Island\Kaldir.bat` dosyasını çalıştırarak tek tıkla kaldırabilirsiniz.

## Özellikler
1. **Sistem Tepsisi & Özel Sağ Tık Menüsü:** Saat yanındaki sistem tepsisi ikonundan (sol tık: göster/genişlet, çift tık: ayarlar, sağ tık: menü), adaya sağ tıklayarak veya ada üzerindeki ⚙ ikonundan tüm ayarlara ulaşın.
2. **Tema & Özelleştirme Stüdyosu:** 13 arka plan modu (Şeffaf, Buzlu Cam, Saf Siyah, Mat Siyah, Saf Beyaz, Soft Açık/Koyu, Gece Yarısı, Okyanus, Gün Batımı, Orman, Dinamik Albüm, Özel HEX), 6 ana ekran teması (Gece Kedisi, Gün Batımı Dağları, Aurora, Siber Neon, Minimal, Özel Görsel), 3 müzik kartı düzeni, kapak şekilleri, boyut/konum kaydırıcıları ve canlı önizleme.
3. **7 Modül:** Saat/Medya (SMTC + LRCLIB + kaynak değiştirici + tıklanabilir ilerleme çubuğu), Ağ Trafiği, Donanım İzleme, Bluetooth, Pano Geçmişi, Dosya Tepsisi ve Odak Zamanlayıcı.
4. **Sistem & Gizlilik:** Kamera/Mikrofon aktiflik noktaları, Caps/Num Lock, USB ve güç uyarıları, tam ekran oyun/videolarda otomatik gizlenme.
