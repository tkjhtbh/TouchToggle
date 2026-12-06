# TouchToggle

כפתור אחד שמכבה ומפעיל את מסך המגע ב-Windows. שום דבר לא רץ ברקע.

## התקנה

1. מורידים את `TouchToggle.exe`.
2. לוחצים עליו פעמיים, עונים "כן" ומאשרים הרשאת מנהל.
3. לוחצים על הסמל **Touch** בשולחן העבודה: ירוק = המגע פעיל, אדום = המגע כבוי.

הקובץ לא חתום דיגיטלית. אם מופיעה האזהרה "Windows הגן על המחשב שלך": "מידע נוסף" ואז "הפעל בכל זאת".

**חשוב:** צריך עכבר, משטח מגע או מקלדת (`Ctrl+Alt+T`) כדי להפעיל את המגע מחדש.

## הסרה

דרך "אפליקציות מותקנות" ב-Windows, או בלחיצה נוספת על הקובץ שהורדתם. ההסרה מפעילה את המגע.

## דרישות

Windows 10 או 11 ומסך מגע תקני (HID).

## בנייה מקוד המקור

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

---

**English:** A one-click on/off switch for the Windows touch screen. Run `TouchToggle.exe` to install, then click the **Touch** desktop icon. Nothing runs in the background.
