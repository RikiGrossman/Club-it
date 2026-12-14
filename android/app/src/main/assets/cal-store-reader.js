/* Club it: reads the benefits shown on one list page of Cal's experience store (cal-store.co.il).
   The app runs this inside a hidden view of the store page, on the phone, and gets back JSON text:
   {total: the count the page says it has, items: [{pid, name, price, sub}]}.
   It only reads the page and scrolls it down, so more benefits load. */
(function () {
  var T = function (s) { return String(s || "").replace(/\s+/g, " ").trim(); };
  try { window.scrollTo(0, document.body ? document.body.scrollHeight : 0); } catch (e) {}
  var body = document.body ? T(document.body.innerText) : "";
  var m = body.match(/סה["״׳']{0,2}כ\s*הטבות\s*:?\s*(\d+)/);
  var total = m ? Number(m[1]) : 0;
  var out = {}, list = [];
  var links = document.querySelectorAll('a[href*="pid="]');
  for (var i = 0; i < links.length; i++) {
    var a = links[i];
    var id = (a.getAttribute("href") || "").match(/pid=([0-9A-Fa-f-]{36})/);
    if (!id) continue;
    var pid = id[1].toUpperCase();
    if (out[pid]) continue;
    var p = a.querySelector("p");
    var sub = p ? T(p.textContent) : "";
    // The benefit's name is the first text in the link, outside the short description.
    var walker = document.createTreeWalker(a, NodeFilter.SHOW_TEXT, null), n, first = null;
    while ((n = walker.nextNode())) { if (T(n.data) && !(p && p.contains(n))) { first = n; break; } }
    if (!first) continue; // the picture link of the same benefit
    var name = T(first.data);
    // Its price is the rest of the same heading.
    var head = first.parentElement;
    while (head && head !== a && T(head.textContent) === name && head.parentElement && head.parentElement !== a) head = head.parentElement;
    var rest = T(head ? head.textContent : "");
    if (sub && p && head && head.contains(p)) rest = T(rest.replace(sub, ""));
    var price = rest.indexOf(name) === 0 ? T(rest.slice(name.length)) : "";
    out[pid] = 1;
    list.push({ pid: pid, name: name.slice(0, 200), price: price.slice(0, 120), sub: sub.slice(0, 200) });
  }
  return JSON.stringify({ total: total, items: list });
})();
