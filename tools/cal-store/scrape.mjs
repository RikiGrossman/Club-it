// Collects every benefit from Cal's experience store (cal-store.co.il) into
// android/app/src/main/assets/cal-store.js (bundled in the app) and cal-store.json
// (read by the app at start-up, so a new list shows without a new version).
// Runs in GitHub Actions with Playwright: the store only answers a real browser.
import { chromium } from "playwright";
import { writeFileSync, mkdirSync } from "node:fs";

const BASE = "https://www.cal-store.co.il";
const OUT = process.env.OUT_DIR || "android/app/src/main/assets";
const DEBUG = process.env.DEBUG_DIR || "";

// [category id, app category, words added to search]. More specific first: an item listed
// under several categories takes the first one here.
const CATS = [
  ["FC514884-83BD-40C8-ADFC-25C087E263C8", "fun:music", "הופעה מוסיקה פסטיבל"],
  ["D8982F12-0F04-4EF8-88EA-2E0EDB028B15", "fun:music", "סטנדאפ סטנד אפ"],
  ["245800AC-2319-4AD9-8E0B-55C27B3186B2", "fun:show", "הצגה תיאטרון מחזמר מחול"],
  ["1D78DC57-8C6B-438D-8AB1-AF6A74B60720", "fun:show", "הצגת ילדים ילדים"],
  ["E0D0497C-B57D-46C8-BE0D-A2BB89306D0F", "fun:culture", "מוזיאון תערוכה"],
  ["CD26A9E0-A3A4-4BA0-BEF8-859392D9C1FD", "fun:culture", "קולנוע סרט"],
  ["5ADA5040-AC40-4E70-B5F5-3E9CF0801D89", "fun:learn", "קורס סדנה כושר"],
  ["211C8E1F-CD94-4F87-AB21-73385D979AA0", "fun:attr", "אטרקציה משפחה ילדים"],
  ["3FCFD54E-1165-495E-A750-1A48F94FDBB0", "fun:attr", "אטרקציה"],
  ["04041B3D-B42A-49BA-8EC8-7B4C504C7C24", "fun:attr", "אילת אטרקציה"],
  ["D04CDBB5-2F6F-47C1-BC29-A8E13F84EC58", "spa", "ספא עיסוי טיפול"],
  ["5A03D943-7FF0-4ABB-A920-11FA48133A53", "travel", "חופשה מלון צימר"],
  ["663728AA-F831-43AE-922C-F920B6EE33A9", "travel", "חופשה חו\"ל"],
  ["D33AC6EC-7F0B-43D3-A8D2-869BBBAEB42B", "food", "בית קפה מאפייה"],
  ["B0E087D2-212B-4308-813D-C8693B2563F7", "food", "מזון מהיר מסעדה"],
  ["68D7F4EF-2BA2-4B59-86C2-BFF29B44CA4F", "food", "ארוחה מסעדה"],
  ["A798525D-C8D3-497B-8738-8A8817E90A65", "food", "מארז משלוח יין"],
  ["11FAA02A-199E-4789-B826-4AD4FF5A8994", "shop", "תו קנייה שובר"],
  ["163651DE-FF2A-4DEB-81DB-23880D9D3237", "shop", "ילדים נוער"],
  ["1CEA0B92-BD0E-4444-B781-1BFE0A9FD314", "shop", "בישול אירוח מטבח"],
  ["DE4B363F-BA57-41D9-8DE2-08F0CE9269E5", "shop", "קמפינג טיולים"],
  ["E13F166B-A195-4936-B01C-FEED66E68DE5", "shop", "טקסטיל לבית"],
  ["9E6B134C-A81C-4D66-806B-6D35F989A869", "shop", "חשמל אלקטרוניקה"],
  ["2D59F87A-E565-4D96-B39A-F6BEB73C0AF3", "shop", "אופנה טיפוח"],
  ["88825E18-19A3-4D80-A81C-5961E6BA8464", "shop", "צרכנות"],
  ["3D1E3A26-F0B7-458F-8088-99D6C47F8E8D", "shop", "מזוודה תיק"],
  ["4D0116C0-8D20-4049-80FE-1E4C6D45E776", "travel", "טיסה חו\"ל"],
  ["62781E4B-A3C0-462B-A59E-C51943011426", "travel", "נתב\"ג שדה תעופה"],
  ["0849FF24-9B49-439B-87FD-BCBEFC7891F3", "travel", "חו\"ל"],
  ["D18A846B-402E-4E90-86AD-4BD485DE9063", "travel", "חו\"ל"],
  ["D92292E7-757B-4E2B-82F5-A1D0B5F4D2D0", "travel", "חו\"ל עובדי חברות"],
  ["EE91411E-88D9-4A7F-8416-23F09FDBE102", "travel", "FlyAll טיסה"],
  ["1FAA7A9A-0430-4F7E-B6DB-B9FC8CE7178E", "fun:culture", "קולנוע עובדי חברות"],
  ["AFD0F09C-200E-4EB0-9D5E-F4A54944061A", "travel", "אל על"],
  ["5D883865-13C8-4BF6-B72E-D84D9E4317B2", "travel", "טיסה"],
  // Whole sections, for anything not in a sub-category above.
  ["5036A6B1-6560-4139-8C90-09DF6BBF89F8", "fun:attr", "בילוי"],
  ["C09D1C49-6529-4E49-BF93-22358C041AC7", "food", "אוכל"],
  ["F3873DBB-2B5D-4BC2-93F4-2C3B55C66ED6", "shop", "קניות"],
  ["A94690B6-8F08-4D16-80E6-A59335807B57", "travel", "חופשה"],
  ["5212A307-557A-4EDF-8311-5CAE137D6F49", "travel", "חו\"ל"],
  ["17EC4C4D-FA3E-4276-B205-4634AA500478", "fun:attr", "עובדי חברות"],
  ["8B08E5F8-71E0-4CA3-9805-F7314C149D18", "fun:attr", ""],
];
// Digital vouchers bought in the Cal app are kept by hand in index.html (they open the Cal app).
const SKIP = ["FDA4FB78-FA03-4BA4-8B2B-DCF81D526F5E", "BC195B9F-470A-4D30-AE18-E14B8A01477B"];

const num = s => { const m = String(s || "").replace(/,/g, "").match(/\d+(?:\.\d+)?/); return m ? Number(m[0]) : ""; };
function parsePrice(t) {
  t = (t || "").replace(/\s+/g, " ").trim();
  const from = /החל מ/.test(t);
  const parts = t.split("במקום");
  if (parts.length === 2 && num(parts[0]) !== "" && num(parts[1]) !== "") return { price: num(parts[0]), was: num(parts[1]), from, label: "" };
  if (/^(ב|החל מ)[-\s]*₪?\s*\d/.test(t) && num(t) !== "") return { price: num(t), was: "", from, label: "" };
  return { price: "", was: "", from, label: t };
}

async function readList(page, cid) {
  await page.goto(`${BASE}/productlist.php?cid=${cid}`, { waitUntil: "domcontentloaded", timeout: 60000 });
  try { await page.waitForSelector('a[href*="product.php?pid="]', { timeout: 45000 }); }
  catch {
    const info = await page.evaluate(() => ({ title: document.title, url: location.href,
      links: document.querySelectorAll("a").length, text: document.body ? document.body.innerText.slice(0, 400) : "" }));
    console.log("no products on", cid, JSON.stringify(info));
    return [];
  }
  await page.waitForTimeout(1500);
  return page.evaluate(() => {
    const out = new Map();
    for (const a of document.querySelectorAll('a[href*="product.php?pid="]')) {
      const pid = (a.getAttribute("href").match(/pid=([0-9A-Fa-f-]{36})/) || [])[1];
      if (!pid || out.has(pid.toUpperCase())) continue;
      const head = a.querySelector("h2,h3,h4,[role=heading],[role=document]");
      if (!head) continue;
      const priceEl = head.querySelector("span,div,small");
      const price = priceEl ? priceEl.innerText.replace(/\s+/g, " ").trim() : "";
      let name = head.innerText.replace(/\s+/g, " ").trim();
      if (price && name.endsWith(price)) name = name.slice(0, -price.length).trim();
      const p = a.querySelector("p");
      const sub = p ? p.innerText.replace(/\s+/g, " ").trim() : "";
      if (name) out.set(pid.toUpperCase(), { name, price, sub });
    }
    return [...out].map(([pid, v]) => ({ pid, ...v }));
  });
}

const browser = await chromium.launch();
const page = await browser.newPage({ locale: "he-IL", userAgent: "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36" });
await page.goto(BASE + "/", { waitUntil: "domcontentloaded", timeout: 60000 });
await page.waitForTimeout(8000);
console.log("home", JSON.stringify(await page.evaluate(() => ({ title: document.title, url: location.href,
  products: document.querySelectorAll('a[href*="product.php?pid="]').length, text: document.body ? document.body.innerText.slice(0, 300) : "" }))));
if (DEBUG) { mkdirSync(DEBUG, { recursive: true }); writeFileSync(`${DEBUG}/home.html`, await page.content()); }

const skip = new Set();
for (const cid of SKIP) for (const it of await readList(page, cid)) skip.add(it.pid);

const items = new Map();
const counts = {};
for (const [cid, cat, kw] of CATS) {
  const list = await readList(page, cid);
  counts[cid] = list.length;
  if (DEBUG && cid === CATS[0][0]) writeFileSync(`${DEBUG}/first-list.html`, await page.content());
  for (const it of list) {
    if (skip.has(it.pid)) continue;
    const have = items.get(it.pid);
    if (have) { if (kw && !have.kw.includes(kw)) have.kw += " " + kw; continue; }
    items.set(it.pid, { ...it, cat, kw });
  }
}
await browser.close();

const rows = [...items.values()].map(it => {
  const p = parsePrice(it.price);
  const what = [it.sub, p.label].filter(Boolean).join(" · ") + (p.from ? (it.sub || p.label ? ", החל מ-" : "החל מ-") : "");
  return [it.name, what, p.price, p.was, it.cat, it.pid, it.kw];
});
console.log("category counts", JSON.stringify(counts));
console.log("items", rows.length);
if (rows.length < 100) { console.error("Too few items, keeping the old list."); process.exit(1); }

const updated = new Date().toISOString().slice(0, 10);
const data = { updated, items: rows };
writeFileSync(`${OUT}/cal-store.json`, JSON.stringify(data));
writeFileSync(`${OUT}/cal-store.js`,
  "/* כל ההטבות בחנות החוויות של כאל. נוצר אוטומטית על ידי tools/cal-store/scrape.mjs, לא לערוך ידנית. */\n" +
  "window.CAL_STORE=" + JSON.stringify(data) + ";\n");
