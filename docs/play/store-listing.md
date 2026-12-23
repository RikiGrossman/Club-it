# Club it ב-Google Play: מה למלא ומה ללחוץ

## כתובות
| מה | כתובת |
|---|---|
| מדיניות פרטיות | https://clubit-privacy.onrender.com/ |
| מחיקת חשבון | https://clubit-api.onrender.com/delete-account |

אתר הפרטיות כבר קיים ב-Render (Static Site בשם `clubit-privacy`) ומתעדכן לבד מ-`privacy-site` בענף `main`. **אין צורך להקים אותו.** הנוסח המעודכן ודף מחיקת החשבון יעלו רק אחרי מיזוג ל-`main`.

## לפני ההגשה
1. לפתוח את שתי הכתובות בטלפון ולוודא שהן נטענות.
2. לוודא שתיבת `support.baktanaenglish@gmail.com` עדיין פעילה ושאת קוראת אותה. היא מופיעה במדיניות ובדף המחיקה.
3. לוודא שמייל איפוס סיסמה מגיע (Brevo). דף המחיקה משתמש באותו שירות.
4. ליצור באפליקציה חשבון בדיקה לבודקים של Google (מייל וסיסמה, עם כמה קופונים לדוגמה).

## דף החנות (Grow users ← Store presence ← Main store listing)

**שם (עד 30 תווים):** Club it - ההטבות והקופונים שלי

**תיאור קצר (עד 80 תווים):** כל ההטבות ממועדוני האשראי והקופונים שלך, בחיפוש אחד לפי שם החנות

**תיאור מלא:**
```
עומדים בקופה? מקלידים את שם החנות, ו-Club it מראה אם יש הטבה במועדונים שלכם או קופון שכבר קניתם.

• חיפוש לפי שם חנות או מותג
• הקופונים שלי: יתרה, תוקף, מספר הקופון והיכן מממשים
• תזכורת לפני שקופון פג
• ווידג'ט במסך הבית לחיפוש מהיר
• "בקניון": אילו חנויות בקניון שאתם נמצאים בו נותנות הטבה
• שיתוף קופונים עם בן או בת הזוג

ההטבות נאספו מהעמודים הפתוחים של המועדונים, ומחירים ותנאים משתנים. כדאי לבדוק באתר המועדון לפני שקונים.

Club it היא אפליקציה עצמאית. היא אינה קשורה לכאל, להייטקזון, לבנק הפועלים או לכל מועדון או חנות אחרים, ואינה פועלת מטעמם. השמות שייכים לבעליהם.
```

**קטגוריה:** Shopping. **מייל ליצירת קשר:** support.baktanaenglish@gmail.com

**גרפיקה:** אייקון 512×512, ‏Feature graphic ‏1024×500, ולפחות 2 צילומי מסך. הקבצים בתיקייה `docs/play/assets`.
צילומי המסך הישנים בענף `store-screenshots` הם של האפליקציה הכתומה שהוסרה, ולא להשתמש בהם.

## App content (Policy ← App content)
| סעיף | תשובה |
|---|---|
| Privacy policy | הכתובת למעלה |
| App access | All or some functionality is restricted ← לתת את חשבון הבדיקה |
| Ads | No |
| Content rating | למלא את השאלון: אפליקציית שירות, בלי אלימות, תוכן מיני, הימורים או תוכן שמשתמשים מפרסמים לציבור |
| Target audience | 18 ומעלה |
| News / Health / Government | לא |
| Financial features | האפליקציה לא מספקת שירותים פיננסיים (אין תשלומים, הלוואות או העברת כסף) |

## Data safety
**שאלות פתיחה:** האם נאסף מידע: Yes. מוצפן בתעבורה: Yes. דרכי יצירת חשבון: Username and password, וגם OAuth. כתובת למחיקת חשבון: הכתובת למעלה.
**Shared (שיתוף עם צד שלישי):** לא, לשום סוג. Render, ‏Neon ו-Brevo הם ספקי שירות, ושיתוף קופונים עם בן זוג הוא ביוזמת המשתמש.

| סוג מידע | Collected | Ephemeral | חובה / רשות | מטרות |
|---|---|---|---|---|
| Personal info ← Name | כן | לא | חובה | App functionality, Account management |
| Personal info ← Email address | כן | לא | חובה | App functionality, Account management |
| Personal info ← User IDs | כן | לא | חובה | App functionality, Account management |
| Financial info ← User payment info (מספרי שוברים וכרטיסים, CVV) | כן | לא | רשות | App functionality |
| Financial info ← Other financial info (יתרות) | כן | לא | רשות | App functionality |
| Location ← Approximate location | כן | **כן** | רשות | App functionality |
| Location ← Precise location | כן | **כן** | רשות | App functionality |
| App activity ← Other user-generated content (שמות קופונים, חנויות, הערות) | כן | לא | רשות | App functionality |

לא נאספים: אנשי קשר, תמונות, קבצים, הודעות, מידע בריאותי, מזהי מכשיר, נתוני קריסה או ניתוח.

**המיקום:** נקרא רק כשהאפליקציה פתוחה, במסך "בקניון". נשלח לשרת כדי למצוא את הקניון ולא נשמר. אם יוחלט להוסיף התראה בהגעה לקניון, התשובות כאן ישתנו.

**הערה על CVV:** השרת שומר את הארנק כמו שהוא, בלי הצפנה נוספת. כדאי לשקול להפסיק לסנכרן את ה-CVV לשרת.

## בניית הקובץ להעלאה
1. אחרי מיזוג ל-`main`: ‏GitHub ← Actions ← **Play bundle** ← Run workflow.
2. **package_name**: בדיוק השם שמופיע ב-Play Console. אי אפשר לשנות אותו אחרי ההעלאה הראשונה.
3. **version_code**: להשאיר ריק, אלא אם כבר הועלתה גרסה עם מספר 100 ומעלה.
4. להוריד את ה-artifact ולהעלות את `ClubIt-…-signed.aab`. אם ב-Play כבר רשום מפתח העלאה אחר, לחתום בו את קובץ ה-`unsigned`.

## כניסה עם Google בגרסת החנות
Play חותם מחדש את האפליקציה. לכן צריך ב-Google Cloud ← Credentials ← OAuth client ID מסוג **Android** עם שם החבילה שנבחר, ועם ה-**SHA-1** מ-Play Console ← Setup ← App signing ← App signing key certificate. בלי זה כפתור Google ייכשל למי שהתקין מ-Play.

## פרסום לציבור
בחשבון מפתח **אישי** שנפתח אחרי 13.11.2023, Google דורשת קודם Closed testing עם לפחות 12 בודקים, 14 ימים ברציפות, ורק אז אפשר לבקש Production. כדאי לבדוק את הדרישה ב-Dashboard של Play Console.
