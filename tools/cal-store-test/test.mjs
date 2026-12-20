// Checks the Cal experience-store reading without the real site (it only answers a phone or a home browser):
// 1. cal-store-reader.js reads benefits from pages built like the store's list pages;
// 2. the app's page turns what was read into benefits, in the right tabs, and keeps them.
import { chromium } from "playwright";
import { readFileSync } from "node:fs";
import http from "node:http";

const ASSETS = new URL("../../android/app/src/main/assets/", import.meta.url);
const reader = readFileSync(new URL("cal-store-reader.js", ASSETS), "utf8");
const html = readFileSync(new URL("index.html", ASSETS), "utf8");
const pid = n => `0000${n}`.slice(-4) + "ABCD-1234-4321-ABCD-0123456789AB";

// A list page like www.cal-store.co.il/productlist.php: a picture link and a text link for each benefit.
function listPage(items) {
  const cards = items.map(([n, name, price, sub]) => `
    <div class="card"><div class="img"><a href="/product.php?pid=${pid(n)}&cid=X"><img alt=""></a></div>
    <div class="txt"><a href="/product.php?pid=${pid(n)}&cid=X"><div><div role="document">${name}${price}</div><p>${sub}</p></div></a>
    <button>לפרטים והזמנה ›</button></div></div>`).join("");
  return `<!doctype html><html lang="he" dir="rtl"><body><div>דף הבית › בילוי ופנאי <span>סה"כ הטבות: <strong>${items.length}</strong></span></div>${cards}</body></html>`;
}

const fun = [], food = [];
for (let i = 0; i < 70; i++) fun.push([i, `מופע מספר ${i}`, `<span>ב ₪${100 + i} במקום ₪${200 + i}</span>`, i % 2 ? "היכל מנורה" : ""]);
fun.push([70, "מתן פרץ- קומי", `<span><span>50 ₪</span> הנחה</span>`, "רחבי הארץ"]);
fun.push([71, "ספא מלון יהודה", `<span>החל מ- ₪309 במקום ₪380</span>`, "ירושלים"]);
fun.push([72, "50 ₪ הנחה למופעי סטנד אפ באתר קומי", `<span>COMY</span>`, "בואו ליהנות"]);
for (let i = 100; i < 160; i++) food.push([i, `מסעדה ${i}`, `<span>ב ₪${i} במקום ₪${i + 50}</span>`, ""]);
const voucher = [[100, "מסעדה 100", "<span>ב ₪100</span>", ""]]; // also a digital voucher: left out

const browser = await chromium.launch();
const page = await browser.newPage();
async function read(items) {
  await page.setContent(listPage(items));
  return JSON.parse(await page.evaluate(reader));
}
const fail = m => { console.error("FAIL:", m); process.exitCode = 1; };

const r1 = await read(fun);
if (r1.total !== fun.length) fail(`total ${r1.total}`);
if (r1.items.length !== fun.length) fail(`read ${r1.items.length} of ${fun.length}`);
const first = r1.items[0], comi = r1.items.find(x => x.name === "מתן פרץ- קומי"), spa = r1.items.find(x => x.name === "ספא מלון יהודה");
if (first.price !== "ב ₪100 במקום ₪200" || first.sub !== "") fail("first " + JSON.stringify(first));
if (!comi || comi.price !== "50 ₪ הנחה" || comi.sub !== "רחבי הארץ") fail("comi " + JSON.stringify(comi));
if (!spa || spa.price !== "החל מ- ₪309 במקום ₪380") fail("spa " + JSON.stringify(spa));
const r2 = await read(food), r3 = await read(voucher), r4 = await read([fun[71]]);
console.log("reader ok:", r1.items.length, r2.items.length);

// What CalStoreReader.java hands the app's page.
const payload = JSON.stringify({ pages: [
  { cid: "FDA4FB78-FA03-4BA4-8B2B-DCF81D526F5E", items: r3.items },
  { cid: "FC514884-83BD-40C8-ADFC-25C087E263C8", items: r1.items.slice(0, 10) },
  { cid: "D04CDBB5-2F6F-47C1-BC29-A8E13F84EC58", items: r4.items },
  { cid: "5036A6B1-6560-4139-8C90-09DF6BBF89F8", items: r1.items },
  { cid: "C09D1C49-6529-4E49-BF93-22358C041AC7", items: r2.items },
] });

// The app's page, served locally (localStorage needs an http page), with a stand-in for the app.
const server = http.createServer((q, s) => { s.setHeader("content-type", "text/html; charset=utf-8"); s.end(html); }).listen(0);
const url = `http://127.0.0.1:${server.address().port}/`;
const ctx = await browser.newContext({ userAgent: "Mozilla/5.0 ClubItApp/1.0.99" });
await ctx.addInitScript(p => {
  window.__asked = 0;
  localStorage.setItem("clubit-terms", "1"); // the first-run terms dialog would cover the page
  window.ClubItNative = { share() {}, readCalStore() { window.__asked++; setTimeout(() => window.onCalStore(p), 50); } };
}, payload);
const app = await ctx.newPage();
app.on("pageerror", e => fail("page error " + e.message));
await app.route(/fonts\.(googleapis|gstatic)\.com/, r => r.abort());
await app.goto(url + "#fun");
await app.waitForTimeout(600);
const s1 = await app.evaluate(() => {
  const st = JSON.parse(localStorage.getItem("clubit-calstore") || "null");
  return { asked: window.__asked, saved: st && st.items.length, fcnt: document.querySelector("#fcnt").textContent,
    html: document.querySelector("#fres").innerHTML };
});
console.log("page:", s1.asked, s1.saved, s1.fcnt);
if (s1.asked !== 1) fail("asked " + s1.asked);
if (s1.saved !== fun.length + food.length - 1) fail("saved " + s1.saved); // one restaurant is a digital voucher
if (!s1.html.includes("מופע מספר 5") || !s1.html.includes(pid(5))) fail("show missing from the fun tab");
if (!s1.html.includes("ספא מלון יהודה")) fail("spa missing");

await app.click('[data-f="spa"]');
if (!(await app.locator("#fres").innerHTML()).includes("ספא מלון יהודה")) fail("spa tab");
await app.click('[data-f="music"]');
const music = await app.locator("#fres article").count();
if (music < 10) fail("music tab " + music);

// Search finds a store benefit, and a reopened app keeps the list without asking again today.
await app.goto(url + "#search");
await app.fill("#q", "מסעדה 120");
await app.waitForTimeout(200);
if (!(await app.locator("#res").innerHTML()).includes(pid(120))) fail("search");
const app2 = await ctx.newPage();
await app2.route(/fonts\.(googleapis|gstatic)\.com/, r => r.abort());
await app2.goto(url + "#clubs");
await app2.waitForTimeout(300);
const s2 = await app2.evaluate(() => ({ asked: window.__asked, txt: document.querySelector("#clublist").innerText }));
if (s2.asked !== 0) fail("asked again the same day");
if (!/חנות החוויות מעודכנת/.test(s2.txt)) fail("clubs line: " + s2.txt.slice(0, 200));
console.log(s2.txt.split("\n").slice(0, 3).join(" | "));

await browser.close();
server.close();
if (!process.exitCode) console.log("all good");
