const { test } = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const { createRequire } = require("node:module");
const root = path.resolve(__dirname, "../..");
const projectRequire = createRequire(path.join(root, "apps/storefront/package.json"));
const ts = process.env.SOUQ_TEST_TYPESCRIPT ? require(process.env.SOUQ_TEST_TYPESCRIPT) : projectRequire("typescript");
const sourceCache = new Map();
function load(rel) {
  const file = path.resolve(root, rel);
  if (sourceCache.has(file)) return sourceCache.get(file).exports;
  const mod = {exports:{}};
  sourceCache.set(file,mod);
  const output = ts.transpileModule(fs.readFileSync(file,"utf8"),{
    compilerOptions:{target:ts.ScriptTarget.ES2022,module:ts.ModuleKind.CommonJS}
  }).outputText;
  const localRequire = name => {
    if(name.startsWith(".")) {
      const full=path.resolve(path.dirname(file),name);
      const candidate=[full, full+".ts", full+".tsx"].find(f=>fs.existsSync(f)&&fs.statSync(f).isFile());
      if(candidate)return load(candidate);
    }
    return projectRequire(name);
  };
  new Function("require","module","exports",output)(localRequire,mod,mod.exports);
  return mod.exports;
}
const feature="apps/storefront/src/features/";
const cart=load(feature+"customer-experience/state/cart-validation.ts");
const validation=load(feature+"customer-experience/utils/preview-validation.ts");
const {productCatalog}=load(feature+"products/data/products.data.ts");
const {quotationDate}=load(feature+"customer-experience/data/quotation-records.data.ts");
const {csvCell}=load("apps/admin/src/features/admin-portal/utils/csv.ts");
const product=productCatalog.find(p=>p.variants?.length);
const offer=product.offers.find(o=>o.inStock);
const variant=product.variants[0];
const sample={productSlug:product.slug,sellerOfferId:offer.id,quantity:2,unitPrice:offer.price,variantId:variant.id,color:product.colors[0]};
const file=(name,size=1024,type="application/pdf")=>({name,size,type});
test("normal cart uses catalog variant and computes a stable line ID",()=>{
  const item=cart.normalizeCartItem(sample);
  assert.equal(item.unitPrice,variant.price);
  assert.equal(item.quantity,2);
  assert.equal(item.id,cart.normalizeCartItem({...sample,id:"unused"}).id);
});
test("stored cart is repriced from the catalog rather than trusting browser values",()=>{
  const state=cart.decodeCartStorage(JSON.stringify({cartItems:[{...sample,unitPrice:0}]}));
  assert.equal(state.cartItems[0].unitPrice,variant.price);
});
test("unknown product, seller, variant and color are rejected",()=>{
  for(const patch of [{productSlug:"unknown"},{sellerOfferId:"unknown"},{variantId:"unknown"},{color:"unknown"}])
    assert.equal(cart.normalizeCartItem({...sample,...patch}),null);
});
test("invalid quantities fail and valid quantities are bounded",()=>{
  for(const v of [NaN,Infinity,-Infinity,"2",undefined])assert.equal(cart.cartQuantity(v),undefined);
  assert.equal(cart.cartQuantity(500),10);
  assert.equal(cart.cartQuantity(1.9),1);
  assert.equal(cart.cartQuantity(0),1);
});
test("duplicate cart lines merge without exceeding quantity limit",()=>{
  const row=cart.normalizeCartItem({...sample,quantity:8});
  assert.equal(cart.mergeCartLine([row],row)[0].quantity,10);
  assert.equal(cart.decodeCartStorage(JSON.stringify({cartItems:[row,row]})).cartItems.length,1);
});
test("wishlist and quotation product lists drop unknown and duplicate IDs",()=>{
  assert.deepEqual(cart.knownProductSlugs([product.slug,product.slug,"unknown",4]),[product.slug]);
});
test("malformed, absent and oversized saved cart state is handled",()=>{
  for(const data of [null,"not-json","[]","null"," ".repeat(512001)])assert.deepEqual(cart.decodeCartStorage(data).cartItems,[]);
});
test("contact validation rejects blank, malformed and excessively long values",()=>{
  assert.equal(validation.validText("  ",120),false);
  assert.equal(validation.validEmail("qa@example.test"),true);
  assert.equal(validation.validEmail("no-at"),false);
  assert.equal(validation.validPhone("+20 100 555 0100"),true);
  assert.equal(validation.validPhone("not-a-phone"),false);
  assert.equal(validation.validText("x".repeat(121),120),false);
});
test("quotation requires at least one named room with valid quantity and area",()=>{
  const room={name:"Living room",quantity:1,area:"30",notes:""};
  assert.equal(validation.validRooms([room]),true);
  for(const change of [{name:" "},{quantity:0},{quantity:1.5},{area:"-5"},{area:"Infinity"}])assert.equal(validation.validRooms([{...room,...change}]),false);
  assert.equal(validation.validRooms([]),false);
  assert.equal(validation.validRooms(Array(51).fill(room)),false);
  assert.equal(validation.validOptionalArea(""),true);
});
test("plan selection rejects invalid formats, empty files and excess size",()=>{
  assert.equal(validation.validPlan(file("plan.pdf")),true);
  assert.equal(validation.validPlan(file("plan.pdf",0)),false);
  assert.equal(validation.validPlan(file("plan.exe")),false);
  assert.equal(validation.validPlan(file("plan.pdf",1024,"image/png")),false);
  assert.equal(validation.validPlan(file("plan.pdf",21*1024*1024)),false);
});
test("plan selection limits total bytes, count and duplicates",()=>{
  assert.equal(validation.selectPlans([],Array.from({length:6},(_,i)=>file(i+".pdf"))).files.length,5);
  assert.equal(validation.selectPlans([],Array.from({length:3},(_,i)=>file(i+".pdf",20*1024*1024))).files.length,2);
  assert.equal(validation.selectPlans([file("plan.pdf")],[file("plan.pdf")]).rejected,true);
});
test("quotation date formatting handles full ISO dates and bad dates",()=>{
  assert.notEqual(quotationDate("2026-12-13T10:00:00Z","en"),"—");
  assert.notEqual(quotationDate("2026-12-13T10:00:00+02:00","ar"),"—");
  assert.notEqual(quotationDate("2026-12-13","en"),"—");
  assert.equal(quotationDate("bad","en"),"—");
});
test("CSV export quotes text and neutralizes formula-like cells",()=>{
  assert.equal(csvCell('A,"B"'),'"A,""B"""');
  for(const v of ["=1+1"," +1"," \t-1","\ntext","@text"]) assert.ok(csvCell(v).startsWith('"\''));
});
test("payment confirmation route is gated to development QA",()=>{
  const source=fs.readFileSync(path.join(root,"apps/storefront/src/app/[locale]/checkout/success/page.tsx"),"utf8");
  assert.match(source,/NODE_ENV==="development"/);
  assert.match(source,/SOUQ_VISUAL_QA==="1"/);
  assert.match(source,/status=\{referencePreview \? "success" : "pending"\}/);
});

test("admin and company production previews require explicit opt-in",()=>{
  for (const app of ["admin","company"]) {
    const source=fs.readFileSync(path.join(root,`apps/${app}/src/proxy.ts`),"utf8");
    assert.match(source,/NODE_ENV === "production"/);
    assert.match(source,/SOUQ_ALLOW_PUBLIC_PREVIEW !== "1"/);
    assert.match(source,/status: 503/);
    assert.match(source,/\/en\/:path\*/);
    assert.match(source,/\/ar\/:path\*/);
  }
});


// Route-level regression tests. These exercise the transpiled route functions
// with a minimal JSX/runtime mock, not the Next.js prerenderer.
function loadRouteForTest(relative, nodeEnv, qaFlag) {
  const file = path.join(root, "apps/storefront/src/app/[locale]", relative, "page.tsx");
  const output = ts.transpileModule(fs.readFileSync(file, "utf8"), {
    compilerOptions: {
      target: ts.ScriptTarget.ES2022,
      module: ts.ModuleKind.CommonJS,
      jsx: ts.JsxEmit.ReactJSX,
    },
  }).outputText;
  const mod = { exports: {} };
  const Suspense = Symbol("Suspense");
  const jsx = (type, props) => ({ type, props });
  const stubs = {
    "react": { Suspense },
    "react/jsx-runtime": { jsx, jsxs: jsx },
    "next/navigation": { notFound() { throw new Error("NOT_FOUND"); } },
    "next-intl/server": { getTranslations: async () => (key) => key },
  };
  const mockRequire = (name) => {
    if (name in stubs) return stubs[name];
    if (name.endsWith("/quotation-records.data")) {
      return { normalQuotationRecords: [{ id: "normal" }], referenceQuotationRecords: [{ id: "qa" }] };
    }
    if (name.startsWith("@/features/")) {
      const component = name.split("/").at(-1);
      return { [component]: component };
    }
    throw new Error(`Unexpected route import: ${name}`);
  };
  new Function("require", "module", "exports", "process", output)(
    mockRequire, mod, mod.exports, { env: { NODE_ENV: nodeEnv, SOUQ_VISUAL_QA: qaFlag } },
  );
  return { route: mod.exports.default, Suspense };
}

test("production payment route never consumes request search parameters", () => {
  const { route } = loadRouteForTest("checkout/success", "production", "1");
  const searchParams = { get then() { throw new Error("Runtime query must not be read"); } };
  const view = route({ searchParams });
  assert.equal(view.type, "CheckoutResultPage");
  assert.equal(view.props.status, "pending");
  assert.notEqual(view.props.referencePreview, true);
});

test("payment QA success requires the explicit development flag and exact query", async () => {
  for (const [env, flag] of [["production", "1"], ["development", undefined]]) {
    const { route } = loadRouteForTest("checkout/success", env, flag);
    assert.equal(route({ searchParams: Promise.resolve({ visualQA: "1" }) }).props.status, "pending");
  }
  const { route, Suspense } = loadRouteForTest("checkout/success", "development", "1");
  for (const [visualQA, status] of [["1", "success"], ["0", "pending"], [["1"], "pending"], [undefined, "pending"]]) {
    const boundary = route({ searchParams: Promise.resolve({ visualQA }) });
    assert.equal(boundary.type, Suspense);
    assert.equal(boundary.props.fallback.props.status, "pending");
    const child = boundary.props.children;
    const result = await child.type(child.props);
    assert.equal(result.props.status, status);
  }
});

test("production companies and account quotations do not read QA parameters", () => {
  for (const name of ["companies", "account/quotations"]) {
    const { route } = loadRouteForTest(name, "production", "1");
    const searchParams = { get then() { throw new Error("Runtime query must not be read"); } };
    assert.equal(route({ searchParams }).props.referencePreview, false);
  }
});

test("quotation deep links read request data inside Suspense and keep QA step gated", async () => {
  for (const [env, flag, step] of [["production", "1", 0], ["development", "1", 5]]) {
    const { route, Suspense } = loadRouteForTest("quotations/new", env, flag);
    const boundary = route({ searchParams: Promise.resolve({ company: "hazer", visualQA: "1", stage: "5" }) });
    assert.equal(boundary.type, Suspense);
    const child = boundary.props.children;
    const result = await child.type(child.props);
    assert.equal(result.props.initialCompany, "hazer");
    assert.equal(result.props.initialStep, step);
  }
});

test("quotation details use normal records in production and preserve notFound", async () => {
  const { route, Suspense } = loadRouteForTest("account/quotations/[id]", "production", "1");
  const searchParams = { get then() { throw new Error("Runtime query must not be read"); } };
  const view = route({ params: Promise.resolve({ id: "normal" }), searchParams });
  assert.equal(view.type, Suspense);
  const child = view.props.children;
  const recordView = await child.type(child.props);
  const result = recordView.type(recordView.props);
  assert.equal(result.props.quotation.id, "normal");
  assert.equal(result.props.referencePreview, false);
  const missing = route({ params: Promise.resolve({ id: "qa" }), searchParams }).props.children;
  const missingRecordView = await missing.type(missing.props);
  assert.throws(() => missingRecordView.type(missingRecordView.props), /NOT_FOUND/);
});

const {groupCartBySeller,selectSeller}=load(feature+"customer-experience/state/seller-cart.ts");
const first=cart.normalizeCartItem(sample);
const second=cart.normalizeCartItem({...sample,sellerOfferId:product.offers[1].id,quantity:3});
test("multi-seller checkout always needs an explicit, known seller",()=>{
 const {sellerGroups}=groupCartBySeller([first,second]);
 assert.equal(sellerGroups.length,2);
 assert.equal(selectSeller(sellerGroups),undefined);
 assert.equal(selectSeller(sellerGroups,"unknown"),undefined);
 assert.equal(selectSeller(sellerGroups,offer.sellerName).subtotal,2*variant.price);
});
test("summary counts units across variants and totals their prices",()=>{
 const other=cart.normalizeCartItem({...sample,variantId:product.variants[1].id,quantity:4});
 const group=selectSeller(groupCartBySeller([first,other]).sellerGroups);
 assert.equal(group.quantity,6);
 assert.equal(group.subtotal,first.unitPrice*2+other.unitPrice*4);
});
test("unresolved items remain removable without entering checkout",()=>{
 const invalid={...first,productSlug:"retired"};
 const result=groupCartBySeller([invalid]);
 assert.deepEqual(result.unavailable,[invalid]);
 assert.equal(result.sellerGroups.length,0);
});
test("featured products have catalog offers and names in both languages",()=>{
 const {productPreviews}=load(feature+"home/data/home.data.ts");
 assert.equal(productPreviews.length,4);
 for(const item of productPreviews) {
  assert.ok(productCatalog.includes(item));
  assert.ok(item.offers.some(offer=>offer.inStock));
  for(const locale of ["en","ar"])assert.ok(require(path.join(root,"apps/storefront/messages",locale+".json")).Catalog.items[item.messageKey].title);
 }
});

test("Portal filters combine both searches with status and support both owner fields", () => {
  const { filterRecords } = load("packages/ui/src/records.ts");
  const item = { id: "R-1", title: "Lamp", subtitle: "Desk", status: "new", date: "Today" };
  const rows = [{ ...item, customer: "Amal" }, { ...item, id: "R-2", owner: "Salma" }];
  assert.deepEqual(filterRecords(rows, " LAMP ", "amal", "new"), [rows[0]]);
  assert.deepEqual(filterRecords(rows, "desk", "Salma", "all"), [rows[1]]);
  assert.deepEqual(filterRecords(rows, "", "", "done"), []);
});

test("Department storage accepts an empty menu and rejects corrupt or repeated entries", () => {
  const { readDepartments, defaultDepartments } = load("packages/ui/src/department-config.ts");
  const item = defaultDepartments[0];
  assert.deepEqual(readDepartments("[]"), []);
  assert.deepEqual(readDepartments(JSON.stringify([item])), [item]);
  for (const value of [[item, item], [null], [{ ...item, categories: ["audio", "audio"] }],
    [{ ...item, categories: ["unknown"] }], [{ ...item, ar: " " }]]) {
    assert.equal(readDepartments(JSON.stringify(value)), defaultDepartments);
  }
  assert.equal(readDepartments("{"), defaultDepartments);
});

test("Preview order validation rejects invalid amounts, steps, empty lines and repeated IDs", () => {
  const { validOrders } = load("packages/ui/src/services/order-preview.ts");
  const row = { id: "SS-9", seller: "A", lines: ["Lamp"], total: 9, step: 2 };
  assert.ok(validOrders([row]));
  assert.equal(validOrders([row, row]), false);
  for (const patch of [{total: -1}, {total: Infinity}, {step: 6}, {step: 1.5}, {lines: []}]) {
    assert.equal(validOrders([{ ...row, ...patch }]), false);
  }
});

test("Preview order creation discards contact fields and only delivered orders enter returns", () => {
  const { previewOrders } = load("packages/ui/src/services/order-preview.ts");
  const globals = ["window", "localStorage"].map(key => [key, Object.getOwnPropertyDescriptor(globalThis, key)]);
  let raw = "[]";
  try {
    Object.defineProperty(globalThis, "localStorage", {configurable: true, value: {
      getItem: () => raw, setItem: (_, text) => { raw = text; }
    }});
    Object.defineProperty(globalThis, "window", {configurable: true, value: new EventTarget()});
    previewOrders.create({ seller: "A", lines: ["Lamp"], total: 9, phone: "private" });
    const [row] = previewOrders.list();
    assert.equal(row.phone, undefined);
    previewOrders.requestReturn(row.id);
    assert.equal(previewOrders.list()[0].step, 0);
    raw = JSON.stringify([{ ...row, step: 2 }]);
    previewOrders.requestReturn(row.id);
    assert.equal(previewOrders.list()[0].step, 3);
  } finally {
    for (const [key, descriptor] of globals) {
      if (descriptor) Object.defineProperty(globalThis, key, descriptor);
      else delete globalThis[key];
    }
  }
});
