# Club it

Club it מרכזת במקום אחד את ההטבות שמגיעות למשק הבית ממועדונים, מכרטיסי אשראי ומגורמים נוספים (מקס, כאל, פיס וכו').
מקלידים שם של חנות, ומקבלים מיד את ההטבות שבתוקף מהמועדונים שסימנתם בהגדרות, עם כפתור שמוביל למימוש ההטבה.

הקוד מממש את שלב 1 (MVP אישי) לפי מסמך האפיון, ובנוי כבר עכשיו לריבוי משתמשים ומשקי בית לקראת שלב 2.

## מבנה הפתרון

| פרויקט | תפקיד |
|---|---|
| `src/ClubIt.Domain` | ישויות (Club, Category, Merchant, MerchantAlias, Branch, Benefit, BenefitBranch, Household, HouseholdClub) ונרמול שמות לחיפוש |
| `src/ClubIt.Contracts` | DTOs משותפים לשרת ולאפליקציה |
| `src/ClubIt.Application` | לוגיקה עסקית: חיפוש, הטבות, רשתות וסניפים, הגדרות משק בית |
| `src/ClubIt.Infrastructure` | EF Core (PostgreSQL + מיגרציות), ASP.NET Core Identity, JWT, נתוני בסיס |
| `src/ClubIt.Api` | ASP.NET Core Web API |
| `src/ClubIt.Mobile.Core` | לקוח API ו-ViewModels לכל המסכים, ללא תלות ב-MAUI (ניתן לבדיקה) |
| `src/ClubIt.Mobile` | אפליקציית ‎.NET MAUI לאנדרואיד ו-iOS, בעברית וב-RTL |
| `tests/ClubIt.Tests` | בדיקות אינטגרציה לשרת ול-ViewModels מול שרת אמיתי בזיכרון |

האפליקציה מדברת רק עם ה-API, ולא ישירות עם מסד הנתונים.

## דרישות

- .NET SDK 10
- PostgreSQL 16 (או Docker)
- לאפליקציה: ה-workload של MAUI (`dotnet workload install maui`). כדי לבנות ל-iOS צריך Mac.

## הרצת השרת

```bash
docker compose up -d                 # PostgreSQL מקומי (clubit/clubit)
dotnet tool restore
dotnet run --project src/ClubIt.Api  # http://localhost:5136
```

בעלייה השרת מריץ את המיגרציות ומזין את נתוני הבסיס: מועדונים, קטגוריות, רשתות נפוצות וכמה סניפים.
את ההטבות עצמן משק הבית מזין ידנית (שלב 1).

כדי לנסות בלי PostgreSQL אפשר להריץ עם SQLite:

```bash
cd src/ClubIt.Api
Database__Provider=Sqlite ConnectionStrings__ClubIt="Data Source=clubit.db" dotnet run
```

### הגדרות

| מפתח | ברירת מחדל | הערות |
|---|---|---|
| `ConnectionStrings:ClubIt` | PostgreSQL מקומי | |
| `DATABASE_URL` | – | כתובת בפורמט `postgresql://...` כמו ש-Neon ו-Render נותנים. אם מוגדרת, היא גוברת על `ConnectionStrings:ClubIt` |
| `Database:Provider` | `Postgres` | `Sqlite` לניסוי מקומי (בלי מיגרציות) |
| `Jwt:SigningKey` | ריק | **חובה**, לפחות 32 תווים. בפיתוח מוגדר ב-`appsettings.Development.json`. בייצור יש לספק אותו כסוד (למשל משתנה סביבה `Jwt__SigningKey`) |
| `Jwt:ExpirationDays` | 30 | |
| `Email:BrevoApiKey` (מומלץ ב-Render החינמי, שחוסם SMTP), `Email:SmtpHost`, `Email:SmtpPort` (587), `Email:UseSsl` (true), `Email:UserName`, `Email:Password`, `Email:From` | ריק | שרת SMTP לשליחת קוד איפוס סיסמה (למשל משתני סביבה `Email__SmtpHost`). בלי `SmtpHost` לא נשלחים מיילים, ו"שכחתי סיסמה" לא תעבוד |
| `Google:ClientId` | ריק | ה-Web client ID של Google Cloud, לכניסה עם Google (משתנה סביבה `Google__ClientId`). ריק = הכניסה עם Google כבויה בשרת |

השרת לא יעלה אם מפתח ה-JWT חסר או קצר מדי.

## הרצת האפליקציה

```bash
dotnet build src/ClubIt.Mobile -f net10.0-android -t:Run   # אמולטור אנדרואיד
dotnet build src/ClubIt.Mobile -f net10.0-ios -t:Run       # סימולטור iOS (ב-Mac)
```

בגרסת Debug האפליקציה פונה לשרת שרץ על מחשב הפיתוח (`10.0.2.2:5136` באמולטור אנדרואיד, `localhost:5136` ב-iOS).
בכל גרסה אפשר לשנות את כתובת השרת במסך הכניסה ("הגדרות שרת"). כתובת ברירת מחדל קובעים בבנייה עם `-p:ClubItApiUrl=...`.

## העלאה לאוויר

השרת רץ בחינם על [Render](https://render.com), ומסד הנתונים על [Neon](https://neon.com).
מסד הנתונים החינמי של Render נמחק אחרי 30 יום, ולכן הוא לא בשימוש.

1. **מסד נתונים:** פותחים פרויקט ב-Neon ומעתיקים את ה-Connection string (מתחיל ב-`postgresql://`).
2. **שרת:** ב-Render בוחרים New ← Blueprint ← הריפו הזה. Render קורא את `render.yaml` ומבקש את `DATABASE_URL`; מדביקים שם את הכתובת מ-Neon. מפתח ה-JWT נוצר אוטומטית.
3. בסיום מקבלים כתובת כמו `https://clubit-api.onrender.com`. בדיקה: `/health` מחזיר `{"status":"ok"}`.

השרת החינמי נכבה אחרי כרבע שעה בלי שימוש, והבקשה הראשונה אחרי זה מעירה אותו תוך כדקה. האפליקציה מחכה עד 90 שניות.

### כניסה עם Google (אפליקציית MAUI והשרת)

במסך הכניסה של אפליקציית ה-MAUI יש כפתור "המשך עם Google" בנוסף לאימייל וסיסמה. הטלפון מציג את בורר החשבונות של אנדרואיד (Credential Manager), מקבל ID token של Google ושולח אותו ל-`POST /api/auth/google`. השרת מאמת אותו מול Google, ומחזיר JWT של Club it כמו בהתחברות רגילה. מי שכבר רשומה עם אותו מייל נכנסת לאותו חשבון; מי שחדשה ממלאת קודם שם משק בית או קוד הצטרפות בטופס ההרשמה ואז לוחצת על Google.
(אפליקציית ההטבות שבתיקייה `android/` נשארת בלי חשבונות, ולכן אין בה כניסה.)

הגדרות חד-פעמיות (לא בקוד):
1. **Google Cloud Console** ← APIs & Services ← OAuth consent screen: שם, מייל תמיכה, ו-Publish app.
2. Credentials ← Create credentials ← OAuth client ID ← **Web application**. לא צריך redirect URI. שומרים את ה-**Client ID**.
3. באותו פרויקט: Create credentials ← OAuth client ID ← **Android**: Package name `com.clubit.app`, ו-**SHA-1** של מפתח החתימה של ה-APK. צריך מפתח קבוע (הסודות `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`), אחרת כל בנייה נחתמת במפתח אחר והכניסה תיכשל. את ה-SHA-1: `keytool -list -v -keystore <הקובץ> -alias <ה-alias>`.
4. **Render** ← השירות clubit-api ← Environment: `Google__ClientId` = ה-Client ID מסעיף 2.
5. **GitHub** ← Settings ← Secrets and variables ← Actions ← Variables: `GOOGLE_WEB_CLIENT_ID` = אותו Client ID. בלעדיו הכפתור מוסתר באפליקציה.

### האפליקציה לטלפון

ה-workflow `Android app` בונה APK בכל שינוי באפליקציה ב-`main` (וגם ידנית מ-Actions), ומפרסם אותו ב-Release בשם `android-latest`.
בטלפון: נכנסים לדף ה-Release, מורידים את `ClubIt.apk` ופותחים אותו.

הגדרות אופציונליות ב-Settings ← Secrets and variables ← Actions:

| שם | סוג | מה עושה |
|---|---|---|
| `CLUBIT_API_URL` | Variable | כתובת השרת שתיכנס לאפליקציה כברירת מחדל |
| `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS` | Secrets | מפתח חתימה קבוע. בלעדיו כל גרסה נחתמת במפתח אחר, וכדי לעדכן צריך להסיר את הגרסה הקודמת |

## אפליקציית ההטבות (בלי שרת)

בתיקייה `android/` יש אפליקציית אנדרואיד קטנה שמציגה את עמוד ההטבות של Club it, עם כל ההטבות בתוכה (כאל, הייטקזון ופועלים וונדר). היא לא צריכה שרת, חשבון או כניסה, ובחירת המועדונים נשמרת בכל טלפון בנפרד.

- **קישורים:** הטבה של כאל או הייטקזון עם דף משלה נפתחת ישר בדף ההטבה. שוברים דיגיטליים של כאל פותחים את אפליקציית כאל, והטבות פועלים וונדר פותחות את אפליקציית Wonder. אם האפליקציה לא מותקנת, נפתח עמוד המועדון בדפדפן.
- **הקופונים שלי:** שוברים ותווים שכבר קנו, עם יתרה ותוקף. נשמרים רק בטלפון, ומופיעים בחיפוש לפי שם החנות.

- **העמוד:** `android/app/src/main/assets/index.html`. כדי להוסיף מועדון או הטבות עורכים את `CLUBS` ו-`DATA` בקובץ הזה.
- **בנייה:** ה-workflow `Club it app` בונה APK בכל שינוי ב-`android/` ומפרסם אותו ב-Release בשם `app-latest`.
- **התקנה:** בטלפון נכנסים לדף ה-Release ומורידים את `ClubIt.apk`. האפליקציה נחתמת במפתח קבוע מ-`android/signing`, אז גרסה חדשה מותקנת מעל הקודמת ושומרת את הנתונים.

### שיתוף קופונים עם בן או בת זוג

ב"הקופונים שלי" יש "שיתוף קופונים": אחד יוצר קבוצה ומקבל קוד בן 8 תווים, השני מצטרף עם הקוד, ומאותו רגע כל אחד רואה את הקופונים של השני (ברשימה ובחיפוש חנות, עם התג "של ...").
אין חשבונות: כל אחד מחזיק בטלפון טוקן סודי, והשרת שומר רק את ה-hash שלו. כל אחד שולח רק את הקופונים שלו, ואפשר לסמן קופון בודד "לא לשתף". יציאה מהקבוצה מוחקת את הקופונים מהשרת.

- **שרת:** השיתוף דורש את שרת ה-API (ראו "העלאה לאוויר"). האפליקציה מדברת איתו דרך `ShareClient.java`, ורק עם `/api/share`.
- **כתובת השרת:** נקבעת בבנייה מהמשתנה `CLUBIT_SHARE_URL` (ב-Actions: Variable בשם `CLUBIT_API_URL`). ברירת מחדל `https://clubit-api.onrender.com`. בלי שרת שעונה, האפליקציה ממשיכה לעבוד כרגיל והשיתוף פשוט לא מתחבר.
- **API:** `POST /api/share` (יצירה), `POST /api/share/join`, `GET /api/share`, `PUT /api/share/coupons`, `PUT /api/share/me`, `DELETE /api/share`. הטוקן נשלח בכותרת `X-Share-Token`.

## בדיקות

```bash
dotnet test ClubIt.Backend.slnf
```

`ClubIt.Backend.slnf` כולל את כל הפרויקטים חוץ מאפליקציית MAUI, כך שאפשר לבנות ולבדוק בלי ה-workload של MAUI.
הבדיקות מריצות את ה-API מול SQLite זמני, ומכסות הרשמה והצטרפות למשק בית, הרשאות בין משקי בית, חיפוש לפי שם, כינוי וסניף, תוקף, מיון, לשונית יציאות, וה-ViewModels של האפליקציה.

מיגרציה חדשה אחרי שינוי במודל:

```bash
dotnet ef migrations add <Name> --project src/ClubIt.Infrastructure --startup-project src/ClubIt.Infrastructure --output-dir Persistence/Migrations
```

## API

כל ה-endpoints חוץ מהרשמה והתחברות דורשים `Authorization: Bearer <JWT>`. שגיאות מוחזרות כ-Problem Details עם הודעות בעברית.

| Method | Path | תיאור |
|---|---|---|
| POST | `/api/auth/register` | הרשמה: יצירת משק בית (`householdName`) או הצטרפות לקיים (`inviteCode`) |
| POST | `/api/auth/login` | התחברות, מחזיר JWT |
| POST | `/api/auth/forgot-password` | שולח למייל קוד איפוס סיסמה בן 6 ספרות. תמיד מחזיר 204, גם אם הכתובת לא רשומה |
| POST | `/api/auth/reset-password` | `{email, code, newPassword}`: קובע סיסמה חדשה עם הקוד מהמייל |
| POST | `/api/auth/google` | כניסה עם Google ID token (`idToken`). למשתמש חדש גם `householdName` או `inviteCode` |
| GET | `/api/clubs` | כל המועדונים |
| GET | `/api/household` | משק הבית, קוד ההצטרפות והחברים בו |
| GET / PUT | `/api/household/clubs` | המועדונים של משק הבית |
| GET | `/api/benefits/search?q={name}&branchId={id}` | חיפוש הטבות לפי חנות, סניף אופציונלי |
| GET | `/api/benefits/entertainment?clubId={id}` | הטבות יציאות, סינון אופציונלי לפי מועדון |
| GET / PUT / DELETE | `/api/benefits/{id}` | פרטי הטבה, עדכון, מחיקה |
| POST | `/api/benefits` | הוספת הטבה |
| GET | `/api/merchants?q={name}` | חיפוש רשתות (השלמה אוטומטית) |
| POST | `/api/merchants` | הוספת רשת עם כינויים |
| PUT | `/api/merchants/{id}` | עדכון רשת וכינויים |
| GET / POST | `/api/merchants/{id}/branches` | סניפים של רשת, הוספת סניף |
| GET | `/api/categories` | קטגוריות |

בסביבת Development מסמך OpenAPI זמין ב-`/openapi/v1.json`.

## החלטות מימוש

- **חיפוש:** לכל רשת וכינוי נשמר שם מנורמל (אותיות קטנות, בלי רווחים וסימני פיסוק), ולכן "שופר סל", "Shufersal" ו"שופרסל" מוצאים את אותה רשת. ההתאמה חלקית (contains) ורצה במסד הנתונים.
- **כינויים** נשמרים בטבלה נפרדת `MerchantAliases`.
- **בחירת סניף:** כשנבחר סניף מוצגות רק הטבות של הרשת שלו, שתקפות בכל הסניפים או שיש להן רשומה ב-`BenefitBranch` לאותו סניף.
- **מיון:** לפי שם המועדון, ובתוכו לפי תאריך התפוגה הקרוב.
- **תוקף:** `ValidUntil` חובה, והטבה בלעדיו נדחית בשמירה. `ValidFrom` אופציונלי. "היום" מחושב לפי שעון ישראל.
- **הרשאות:** לכל הטבה יש `HouseholdId` של משק הבית שהזין אותה. משתמש רואה ועורך רק את ההטבות של משק הבית שלו. הטבה בלי `HouseholdId` היא הטבה משותפת לכולם, הכנה להטבות הקהילתיות של שלב 2; אפשר לראות אותה אבל לא לערוך. רשתות, סניפים, מועדונים וקטגוריות הם קטלוג משותף.
- **הצטרפות בן/בת זוג:** כל משק בית מקבל קוד הצטרפות בן 8 תווים, שמוצג במסך ההגדרות.
- **אבטחה:** סיסמאות נשמרות דרך Identity, יש נעילה זמנית אחרי 5 ניסיונות כושלים והגבלת קצב על endpoints ההתחברות. באפליקציה ה-JWT נשמר ב-SecureStorage. אין שמירת סיסמאות של מועדונים או כרטיסי אשראי.
- **מימוש הטבה:** רק דרך `RedeemUrl`. קישורי https נפתחים דרך המערכת, כך שקישור אוניברסלי פותח את אפליקציית המועדון אם היא מותקנת. גם קישורי deep link עם scheme משלהם נתמכים.
- `Branch` כולל קווי אורך ורוחב לקראת חיפוש לפי מיקום בשלב 1.5.
