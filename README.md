# YMH219-FaceRecognition

Nesne Tabanli Programlama (YMH 219) dersi kapsaminda gelistirilen, OpenCvSharp4 ile kamera ve goruntu dosyasindan yuz tespiti ve yerel ornek setiyle etiket/guven skoru gosterimi yapan Windows Forms uygulamasidir.

## Kullanilan Teknolojiler
* C# ve .NET Windows Forms
* OpenCvSharp4 ve OpenCvSharp4.runtime.win
* Visual Studio Insiders

## Kurulum ve Calistirma Adimlari
1. Depoyu bilgisayara klonlayin: git clone https://github.com/elifbaburhan/YMH219-FaceRecognition.git
2. NuGet paketlerini (OpenCvSharp4, OpenCvSharp4.runtime.win) yukleyin ve cascades/haarcascade_frontalface_default.xml dosyasinin mevcut oldugunu dogrulayin.
3. Projeyi derleyip (Ctrl + Shift + B) calistirin (F5).

## Temel Ozellikler
* Kamera veya dosyadan goruntu alma ve Haar Cascade ile yuz tespiti (dikdortgen cizimi)
* Kucuk yerel ornek seti (samples/) uzerinden etiket ve guven skoru gosterimi
* OOP yapisi (FaceDetectionResult, FaceRecognitionService)

## Ekran Goruntuleri
![Yuz Tespiti Ekrani 1](screenshots/face1.png)
![Yuz Tespiti Ekrani 2](screenshots/face2.png)
![Yuz Tespiti Ekrani 3](screenshots/face3.png)

## Bilinen Sinirlamalar / Gelistirme Notlari
* Yerel ornek setiyle karsilastirma temel histogram benzerligine dayanir; isik kosullari ve kafa acisi guven skorunu etkileyebilir.

## Ogrenci Bilgileri
* **Ad - Soyad:** Elif Baburhan
* **Ogrenci Numarasi:** 250541022
