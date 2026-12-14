import { chromium } from 'playwright';
import { pathToFileURL } from 'url';
import path from 'path';
const page_url = pathToFileURL(path.resolve('android/app/src/main/assets/index.html')).href;
const sample = { mine: [
  { id: 'a1', name: 'תו מולטיפאס', kind: 'multipass', stores: ['שופרסל', 'אדידס', 'סטימצקי'], bal: 340, link: '', exp: '2027-06-30', note: '', num: '', code: '' },
  { id: 'a2', name: 'שובר BuyMe', kind: '', stores: ['זארה', 'H&M'], bal: 150, link: '', exp: '2027-03-01', note: 'מתנת יום הולדת', num: '', code: '' },
  { id: 'a3', name: 'כרטיס מתנה רמי לוי', kind: '', stores: ['רמי לוי'], bal: 200, link: '', exp: '', note: '', num: '', code: '' }
]};
const browser = await chromium.launch();
const ctx = await browser.newContext({ viewport: { width: 360, height: 640 }, deviceScaleFactor: 3, locale: 'he-IL', isMobile: true, hasTouch: true });
await ctx.addInitScript(s => { if (!localStorage.getItem('clubit')) localStorage.setItem('clubit', s); }, JSON.stringify(sample));
const page = await ctx.newPage();
const shots = [
  ['1-search', '#search', async () => { await page.fill('#q', 'שופרסל'); await page.dispatchEvent('#q', 'input'); }],
  ['2-fun', '#fun', null],
  ['3-mine', '#mine', null],
  ['4-clubs', '#clubs', null],
];
for (const [name, hash, act] of shots) {
  await page.goto(page_url + hash);
  await page.waitForTimeout(800);
  if (act) { await act(); await page.waitForTimeout(800); }
  await page.screenshot({ path: `shots/${name}.png` });
}
await browser.close();
