# زیج | Zij

<p align="center">
  <img src="icon_clean.png" alt="Zij" width="128">
</p>

**زیج** یک تقویم و ساعت فارسی برای نوار وظیفه (Tray) ویندوز ۱۱ است. با بردن نشانگر ماوس روی ساعت و تاریخ گوشه پایین-راست ویندوز، پاپ‌آپ زیج با تاریخ شمسی، تاریخ قمری، تاریخ میلادی، ساعت زنده و مناسبت‌های امروز باز می‌شود. از داخل همین پاپ‌آپ می‌توانید رویداد جدید (با تاریخ و ساعت دلخواه) ثبت کنید و رویدادهایی را که خودتان ثبت کرده‌اید حذف کنید. مناسبت‌های تقویمی (شمسی و قمری) ثابت‌اند و حذف نمی‌شوند.

**Zij** is a Persian (Jalali) + Hijri tray calendar and clock for Windows 11. Hover over the clock/date area in the bottom-right corner of the taskbar to open the popup. You can add a new event with a date and an optional time, and delete the events you added yourself, right from the popup. Built-in calendar events (Jalali and Hijri) are fixed and cannot be deleted. Everything is stored in `events.txt`.

---

## 🚀 اجرا / How to run

۱. فایل `Zij.exe` را دانلود کنید (از بخش **Releases** یا همین مخزن).
۲. روی آن دوبارکلیک کنید. همین!

در اولین اجرا برنامه به‌طور خودکار:

- خودش را در `%LOCALAPPDATA%\Zij\Zij.exe` نصب می‌کند،
- فایل `events.txt` و پوشه `fonts` را (در صورت وجود) کنار آن کپی می‌کند،
- در `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` با نام `Zij` برای اجرای خودکار با ویندوز ثبت می‌شود،
- نسخه نصب‌شده را با سوییچ `--startup` اجرا می‌کند و خودش می‌بندد.

> نیازمندی: ویندوز ۱۰/۱۱ با .NET Framework 4.x (به‌صورت پیش‌فرض نصب است). هیچ نصب اضافه‌ای لازم نیست.

---

## 🖱️ منوی زیج / Tray menu

روی آیکون زیج در نوار وظیفه راست‌کلیک کنید:

| گزینه | کار |
|---|---|
| **اجرای خودکار با ویندوز** | روشن یا خاموش کردن استارتاپ خودکار (تیک کنار آن وضعیت فعلی را نشان می‌دهد) |
| **پوشه مناسبت‌ها (events.txt)** | باز کردن پوشه `%LOCALAPPDATA%\Zij` در ویندوز اکسپلورر؛ اگر `events.txt` نباشد، یک نمونه با راهنما ساخته می‌شود |
| **خروج** | بستن کامل برنامه |

---

## 📝 قالب فایل `events.txt`

فایل `events.txt` در پوشه `%LOCALAPPDATA%\Zij\events.txt` قرار دارد و با کدگذاری **UTF-8** خوانده می‌شود. ساده‌ترین راه ثبت، دکمه «+ ثبت رویداد جدید» در پاپ‌آپ است، اما می‌توانید فایل را دستی هم ویرایش کنید:

```text
# تاریخ شمسی: ماه/روز=متن
4/10=تولد من
1/1=عید نوروز

# تاریخ قمری: H:ماه/روز=متن
H:9/15=ولادت امام حسن مجتبی (ع)
H:10/1=عید سعید فطر

# با ساعت (اختیاری): ماه/روز@HH:mm=متن
4/10@18:30=تولد من (با ساعت)
H:9/15@20:00=جشن
```

- خطوطی که با `#` شروع می‌شوند نادیده گرفته می‌شوند.
- مناسبت‌ها هر سال در همان ماه و روز تکرار می‌شوند (سال در کلید نیامده است).
- در یک روز می‌توانید چند مناسبت بنویسید (هر خط یک مورد، یا جدا کردن با `|`).
- حذف یک رویداد از پاپ‌آپ فقط روی رویدادهایی کار می‌کند که در `events.txt` ثبت شده‌اند؛ همان خط از فایل پاک می‌شود. مناسبت‌های تقویمی داخلی (مثل شب یلدا) ثابت‌اند و دکمه حذف ندارند.

---

## 🛠️ ساخت از سورس / Build from source

فقط به کامپایلر C# داخلی .NET Framework 4 نیاز دارید (بدون نصب ویژوال استودیو):

```bat
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /optimize+ /win32icon:app.ico /out:Zij.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll Zij.cs
```

ساختار مخزن:

```text
Zij.cs                      سورس کامل برنامه (C# WinForms)
app.ico                     آیکون چندسایزی (256, 64, 48, 32, 24, 20, 16)
icon_clean.png              لوگوی تمیز ۲۵۶×۲۵۶ با پس‌زمینه شفاف
fonts/Vazirmatn-*.ttf       قلم فارسی وزیرمتن (Regular و Bold)
fonts/ChakraPetch-Bold.ttf  قلم لاتین برای ساعت و برچسب‌ها
README.md                   همین فایل
```

---

## 📄 مجوز / License

این برنامه برای استفاده شخصی آزاد است. قلم [Vazirmatn](https://github.com/rastikerdar/vazirmatn) تحت مجوز SIL Open Font License و قلم [Chakra Petch](https://github.com/google/fonts/tree/main/ofl/chakrapetch) نیز تحت مجوز SIL Open Font License منتشر شده‌اند.
