# زیگ | ZIG

<p align="center">
  <img src="icon_clean.png" alt="ZIG" width="128">
</p>

**زیگ** یک تقویم و ساعت فارسی برای نوار وظیفه (Tray) ویندوز است. با بردن نشانگر ماوس روی ساعت و تاریخ گوشه پایین-راست ویندوز، پاپ‌آپ زیگ با تاریخ شمسی، تاریخ قمری، تاریخ میلادی، ساعت زنده و مناسبت‌های امروز باز می‌شود. از داخل همین پاپ‌آپ می‌توانید رویداد جدید (شمسی، قمری یا میلادی، با ساعت دلخواه) ثبت کنید و رویدادهایی را که خودتان ثبت کرده‌اید ویرایش یا حذف کنید. با دکمه «روزهای آینده» هم فهرست مناسبت‌های ۳۰ روز آینده را با تاریخ هر روز در هر سه تقویم ببینید؛ در همین پنجره یک کادر جست‌وجو هست که مناسبت‌ها را بر اساس متن پیدا می‌کند. رویدادهایی را هم که خودتان ثبت کرده‌اید از همان‌جا می‌توانید ویرایش یا حذف کنید. رویدادهایی که ساعت دارند، سر ساعت همان روز یک اعلان ویندوز نشان می‌دهند. تاریخ قمری از جدول تقویم رسمی ایران (مرکز تقویم مؤسسه ژئوفیزیک دانشگاه تهران) خوانده می‌شود. مناسبت‌هایی که تعطیل رسمی ایران هستند با نشان «تعطیل» کنار نامشان مشخص شده‌اند. مناسبت‌های تقویمی (شمسی و قمری) ثابت‌اند و حذف نمی‌شوند.

**ZIG** is a Persian (Jalali) + Hijri tray calendar and clock for Windows. Hover over the clock/date area in the bottom-right corner of the taskbar to open the popup. You can add a new event in the Jalali, Hijri or Gregorian calendar, with an optional time. Edit or delete the events you added yourself right from the popup. The **Upcoming** button lists the events of the next 30 days with each day shown in all three calendars, and has a search box to find events by text. The Hijri date comes from the official Iranian calendar table (Calendar Center of the University of Tehran). Official Iranian public holidays carry a «تعطیل» badge next to the event name. Built-in calendar events (Jalali and Hijri) are fixed and cannot be deleted. Everything is stored in `events.txt`. To update, just run the newer `ZIG.exe`: it closes the running copy, replaces it and starts again, and your events stay untouched. Events that have a time also show a Windows notification at that time on their day.

---

## 🚀 اجرا / How to run

۱. فایل `ZIG.exe` را دانلود کنید (از بخش **Releases** یا همین مخزن).
۲. روی آن دوبارکلیک کنید. همین!

در اولین اجرا برنامه به‌طور خودکار:

- خودش را در `%LOCALAPPDATA%\ZIG\ZIG.exe` نصب می‌کند،
- فایل `events.txt` و پوشه `fonts` را (در صورت وجود) کنار آن کپی می‌کند،
- در `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` با نام `ZIG` برای اجرای خودکار با ویندوز ثبت می‌شود،
- نسخه نصب‌شده را با سوییچ `--startup` اجرا می‌کند و خودش می‌بندد.

برای به‌روزرسانی هم فقط فایل `ZIG.exe` جدی‌دتر را اجرا کنید. اگر نسخه قدیمی باز باشد، نسخه جدید آن را می‌بندد، جایگزینش می‌کند و دوباره اجرا می‌شود. فایل `events.txt` دست‌نخورده می‌ماند.

> نیازمندی: ویندوز با .NET Framework 4.x (به‌صورت پیش‌فرض نصب است). هیچ نصب اضافه‌ای لازم نیست.

---

## 🖱️ منوی زیگ / Tray menu

روی آیکون زیگ در نوار وظیفه راست‌کلیک کنید:

| گزینه | کار |
|---|---|
| **اجرای خودکار با ویندوز** | روشن یا خاموش کردن استارتاپ خودکار (تیک کنار آن وضعیت فعلی را نشان می‌دهد) |
| **روزهای آینده (۳۰ روز)** | فهرست مناسبت‌های ۳۰ روز آینده با کادر جست‌وجو؛ هر روز با تاریخ شمسی، قمری و میلادی نوشته می‌شود |
| **پوشه مناسبت‌ها (events.txt)** | باز کردن پوشه `%LOCALAPPDATA%\ZIG` در ویندوز اکسپلورر؛ اگر `events.txt` نباشد، یک نمونه با راهنما ساخته می‌شود |
| **خروج** | بستن کامل برنامه |

---

## 📝 قالب فایل `events.txt`

فهرست مناسبت‌های روزهای آینده از همین رویدادها ساخته می‌شود و در آن هر روز با تاریخ شمسی، قمری و میلادی نمایش داده می‌شود. فایل `events.txt` در پوشه `%LOCALAPPDATA%\ZIG\events.txt` قرار دارد و با کدگذاری **UTF-8** خوانده می‌شود. ساده‌ترین راه ثبت، دکمه «+ ثبت رویداد جدید» در پاپ‌آپ است، اما می‌توانید فایل را دستی هم ویرایش کنید:

```text
# تاریخ شمسی: ماه/روز=متن
4/10=تولد من
1/1=عید نوروز

# تاریخ قمری: H:ماه/روز=متن
H:9/15=ولادت امام حسن مجتبی (ع)
H:10/1=عید سعید فطر

# تاریخ میلادی: G:ماه/روز=متن
G:12/25=کریسمس
G:1/1=آغاز سال نو میلادی

# با ساعت (اختیاری): ماه/روز@HH:mm=متن
4/10@18:30=تولد من (با ساعت)
H:9/15@20:00=جشن
G:12/25@09:00=صبحانه کریسمس
```

- خطوطی که با `#` شروع می‌شوند نادیده گرفته می‌شوند.
- مناسبت‌ها هر سال در همان ماه و روز تکرار می‌شوند (سال در کلید نیامده است).
- در یک روز می‌توانید چند مناسبت بنویسید (هر خط یک مورد، یا جدا کردن با `|`).
- ویرایش و حذف یک رویداد، چه از پاپ‌آپ ساعت و چه از پنجره «روزهای آینده»، فقط روی رویدادهایی کار می‌کند که در `events.txt` ثبت شده‌اند؛ همان خط از فایل تغییر می‌کند یا پاک می‌شود. مناسبت‌های تقویمی داخلی (مثل شب یلدا) ثابت‌اند و دکمه ویرایش و حذف ندارند.

---

## 🛠️ ساخت از سورس / Build from source

فقط به کامپایلر C# داخلی .NET Framework 4 نیاز دارید (بدون نصب ویژوال استودیو):

```bat
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /optimize+ /win32icon:app.ico /out:ZIG.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ZIG.cs
```

ساختار مخزن:

```text
ZIG.cs                      سورس کامل برنامه (C# WinForms)
app.ico                     آیکون چندسایزی (256, 64, 48, 32, 24, 20, 16)
icon_clean.png              لوگوی تمیز ۲۵۶×۲۵۶ با پس‌زمینه شفاف
fonts/Vazirmatn-*.ttf       قلم فارسی وزیرمتن (Regular و Bold)
fonts/ChakraPetch-Bold.ttf  قلم لاتین برای ساعت و برچسب‌ها
README.md                   همین فایل
```

---

## 📄 مجوز / License

این برنامه برای استفاده شخصی آزاد است. قلم [Vazirmatn](https://github.com/rastikerdar/vazirmatn) تحت مجوز SIL Open Font License و قلم [Chakra Petch](https://github.com/google/fonts/tree/main/ofl/chakrapetch) نیز تحت مجوز SIL Open Font License منتشر شده‌اند.
