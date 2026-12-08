import type { AdminLocale, AdminRecord, AdminResourceSection, AdminSection } from "../types/admin-portal.types";

export const adminCopy = {
  en: {
    brand: "SouqSmart",
    brandTagline: "Egypt's smart-home marketplace",
    portal: "Admin Portal",
    workspace: "Platform workspace",
    preview: "Preview workspace · Sample data only",
    adminName: "Ahmed Hassan",
    adminRole: "Super Admin",
    search: "Search companies, products, orders...",
    notifications: "Notifications",
    notificationsEmpty: "You're all caught up.",
    profile: "Account menu",
    language: "Language",
    nav: {
      shipments: "Shipments",
      returns: "Returns",
      refunds: "Refunds",
      overview: "Overview", products: "Products", companies: "Companies", quotations: "Quotations",
      orders: "Orders", payments: "Payments", access: "Access & roles", support: "Support", settings: "Settings",
    },
    common: {
      preview: "Preview only", view: "View details", review: "Review", approve: "Approve", requestRevision: "Request revision",
      resolve: "Mark resolved", assign: "Assign for review", requestInfo: "Request information", save: "Save changes",
      cancel: "Cancel", search: "Search records...", allStatuses: "All statuses", showing: "Showing",
      records: "records", noResults: "No records match your search.", status: "Status", reference: "Reference",
      item: "Item", owner: "Company / owner", updated: "Last updated", value: "Value", actions: "Actions",
      details: "Record details", activity: "Recent activity", close: "Close", sampleNotice: "Actions update this local preview only. Nothing is sent or changed on the live platform.",
      notConfigured: "Not configured", pendingApproval: "Awaiting approval", enabled: "Enabled", disabled: "Disabled",
    },
    pages: {
      shipments: { title: "Shipments", description: "Shipment tracking and fulfillment exceptions." },
      returns: { title: "Returns", description: "Inspect and review illustrative return requests." },
      refunds: { title: "Refunds", description: "Prepare refund review drafts; no money is moved." },
      overview: { title: "Platform overview", description: "A clear view of marketplace operations and what needs attention today." },
      products: { title: "Product moderation", description: "Review new catalog submissions and requested changes before publication." },
      companies: { title: "Company management", description: "Review vendor applications, verification status and marketplace eligibility." },
      quotations: { title: "Quotation requests", description: "Monitor customer requests and coordinate the next operational step." },
      orders: { title: "Order operations", description: "Track marketplace orders and vendor fulfillment progress." },
      payments: { title: "Payments & settlements", description: "Review payment records and reconciliation queues without executing payouts." },
      access: { title: "Access & roles", description: "Review staff access, role boundaries and mandatory administrator security controls." },
      support: { title: "Support center", description: "Keep customer and vendor cases visible and moving toward resolution." },
      settings: { title: "Platform settings", description: "Review operational configuration and keep unapproved commercial policies gated." },
    },
    stats: [
      { label: "Orders this month", value: "1,284", delta: "+12.8%", note: "vs. previous month" },
      { label: "Active companies", value: "86", delta: "+8", note: "approved vendors" },
      { label: "Pending reviews", value: "24", delta: "Needs attention", note: "products & companies" },
      { label: "Open support cases", value: "18", delta: "6 urgent", note: "across the platform" },
    ],
    chartTitle: "Marketplace activity",
    chartSubtitle: "Illustrative order volume · last 7 months",
    chartValue: "Orders processed",
    months: ["Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"],
    activityTitle: "Needs your attention",
    activity: [
      { title: "Vendor application waiting for review", detail: "Aster Solutions · Company verification", time: "12 min ago", tone: "warning" },
      { title: "New product submission", detail: "AVATTO Touch Switch · Catalog moderation", time: "38 min ago", tone: "info" },
      { title: "Payment proof uploaded", detail: "Order SS-10248 · Bank transfer review", time: "1 hour ago", tone: "success" },
    ],
    status: {
      pending: "Pending review", approved: "Approved", revision: "Needs revision", active: "Active", paused: "Paused",
      submitted: "Submitted", progress: "In progress", quoted: "Quoted", processing: "Processing", shipped: "Shipped",
      delivered: "Delivered", failed: "Failed", settled: "Settled", reconciliation: "Reconciliation", open: "Open",
      resolved: "Resolved", draft: "Draft", disabled: "Disabled",
    },
    records: {
      shipments: [
        {"id": "SHP-1048", "title": "Hazer · SS-10248", "subtitle": "Demo carrier · DEMO-1048", "owner": "Hazer Egypt", "date": "08 Dec 2026", "status": "processing", "value": "Preview only"},
        {"id": "SHP-1044", "title": "Hazer · SS-10244", "subtitle": "Demo carrier · DEMO-1044", "owner": "Hazer Egypt", "date": "08 Dec 2026", "status": "shipped", "value": "Preview only"},
      ],
      returns: [
        {"id": "RET-1044", "title": "Smart switch · SS-10244", "subtitle": "Inspection pending", "owner": "Hazer Egypt", "date": "08 Dec 2026", "status": "pending", "value": "Preview only"},
        {"id": "RET-1042", "title": "Smart hub · demo order", "subtitle": "Inspection in progress", "owner": "Hazer Egypt", "date": "08 Dec 2026", "status": "progress", "value": "Preview only"},
      ],
      refunds: [
        {"id": "RF-1044", "title": "Return RET-1044", "subtitle": "Eligibility and amount require review", "owner": "Hazer Egypt", "date": "08 Dec 2026", "status": "pending", "value": "Preview only"},
        {"id": "RF-1040", "title": "Illustrative refund review", "subtitle": "Draft only · no transfer", "owner": "Hazer Egypt", "date": "08 Dec 2026", "status": "draft", "value": "Preview only"},
      ],
      products: [
        { id: "PR-2081", title: "AVATTO Touch Switch", subtitle: "AVT-TS-3G-BK · 3-gang Zigbee", owner: "AVATTO Egypt", date: "08 Dec 2026", status: "pending", value: "3 variants" },
        { id: "PR-2078", title: "Hazer Smart Hub", subtitle: "HZ-HUB-ZB · Multi-protocol hub", owner: "Hazer Egypt", date: "08 Dec 2026", status: "pending", value: "2 variants" },
        { id: "PR-2071", title: "Nova Motion Sensor", subtitle: "NV-SENSOR-PIR · Zigbee", owner: "Nova Technologies", date: "07 Dec 2026", status: "revision", value: "1 variant" },
        { id: "PR-2064", title: "Delta Indoor Camera", subtitle: "DL-CAM-2K · 2K PTZ camera", owner: "Delta Smart", date: "06 Dec 2026", status: "approved", value: "2 variants" },
      ],
      companies: [
        { id: "CO-014", title: "Aster Solutions", subtitle: "Smart systems supplier · Cairo", owner: "Aster Solutions", date: "08 Dec 2026", status: "pending", value: "2 documents" },
        { id: "CO-013", title: "Hazer Egypt", subtitle: "Smart home supplier · Cairo / Giza", owner: "Hazer Egypt", date: "07 Dec 2026", status: "active", value: "Verified" },
        { id: "CO-012", title: "Delta Smart", subtitle: "Smart security & automation", owner: "Delta Smart", date: "06 Dec 2026", status: "revision", value: "1 document missing" },
        { id: "CO-011", title: "Nova Technologies", subtitle: "Connected home products", owner: "Nova Technologies", date: "05 Dec 2026", status: "paused", value: "Sales paused" },
      ],
      quotations: [
        { id: "SQ-1024", title: "Ahmed Apartment", subtitle: "Apartment · 4 rooms · New Cairo", owner: "Hazer Egypt", date: "08 Dec 2026", status: "submitted", value: "AVATTO" },
        { id: "SQ-1023", title: "Sara Residence", subtitle: "Villa · 6 rooms · Sheikh Zayed", owner: "Aster Solutions", date: "07 Dec 2026", status: "progress", value: "Aqara" },
        { id: "SQ-1022", title: "Omar Home", subtitle: "Apartment · 3 rooms · Maadi", owner: "Not assigned", date: "07 Dec 2026", status: "pending", value: "Brand flexible" },
        { id: "SQ-1021", title: "Laila Villa", subtitle: "Villa · Full automation · 6th October", owner: "Delta Smart", date: "06 Dec 2026", status: "quoted", value: "Sonoff" },
      ],
      orders: [
        { id: "SS-10248", title: "Ahmed Mahmoud", subtitle: "Parent order · 2 vendor sub-orders", owner: "Hazer Egypt + AVATTO Egypt", date: "08 Dec 2026", status: "processing", value: "EGP 18,450" },
        { id: "SS-10247", title: "Sara Adel", subtitle: "Parent order · 1 vendor sub-order", owner: "Aster Solutions", date: "07 Dec 2026", status: "shipped", value: "EGP 9,820" },
        { id: "SS-10244", title: "Omar Hassan", subtitle: "Parent order · 2 vendor sub-orders", owner: "Hazer Egypt + Delta Smart", date: "06 Dec 2026", status: "delivered", value: "EGP 24,100" },
        { id: "SS-10239", title: "Mariam Ali", subtitle: "Parent order · 1 vendor sub-order", owner: "Nova Technologies", date: "05 Dec 2026", status: "failed", value: "EGP 4,650" },
      ],
      payments: [
        { id: "PAY-5028", title: "Bank transfer proof", subtitle: "Order SS-10248 · Transfer review", owner: "Ahmed Mahmoud", date: "08 Dec 2026", status: "pending", value: "EGP 18,450" },
        { id: "PAY-5021", title: "Online payment", subtitle: "Order SS-10247 · Provider callback", owner: "Sara Adel", date: "07 Dec 2026", status: "settled", value: "EGP 9,820" },
        { id: "SET-0182", title: "Vendor settlement batch", subtitle: "Reconciliation preview · 4 transactions", owner: "Aster Solutions", date: "06 Dec 2026", status: "reconciliation", value: "EGP 31,600" },
      ],
      access: [
        { id: "USR-001", title: "Ahmed Hassan", subtitle: "Super Admin · Platform owner", owner: "Platform team", date: "08 Dec 2026", status: "active", value: "2FA required" },
        { id: "USR-004", title: "Mona Ibrahim", subtitle: "Admin · Operations", owner: "Platform team", date: "07 Dec 2026", status: "active", value: "2FA required" },
        { id: "USR-008", title: "Omar Fathy", subtitle: "Support Agent · Support", owner: "Platform team", date: "06 Dec 2026", status: "active", value: "Limited access" },
        { id: "USR-011", title: "Salma Nabil", subtitle: "Catalog Reviewer · Products", owner: "Platform team", date: "05 Dec 2026", status: "disabled", value: "Access suspended" },
      ],
      support: [
        { id: "TK-4018", title: "Order tracking update", subtitle: "Customer cannot see vendor shipment", owner: "Ahmed Mahmoud", date: "08 Dec 2026", status: "open", value: "High priority" },
        { id: "TK-4014", title: "Company document review", subtitle: "Vendor asks about required documents", owner: "Aster Solutions", date: "07 Dec 2026", status: "progress", value: "Normal priority" },
        { id: "TK-4009", title: "Product specification correction", subtitle: "Shared product information request", owner: "AVATTO Egypt", date: "06 Dec 2026", status: "resolved", value: "Catalog" },
      ],
      settings: [],
    } satisfies Record<AdminResourceSection, AdminRecord[]>,
    settings: {
      title: "Configuration overview",
      description: "Policies that still require an approved business or legal decision remain inactive.",
      groups: [
        { title: "Marketplace identity", detail: "Platform name, supported languages and regional defaults", state: "Configured", tone: "success" },
        { title: "Commission rules", detail: "Default and company/category overrides · awaiting approved rates", state: "Not configured", tone: "warning" },
        { title: "Subscriptions & promotions", detail: "Plans, entitlements and advertising activation", state: "Gated", tone: "warning" },
        { title: "Payments & settlements", detail: "Provider contracts, collection model and reconciliation policy", state: "Pending decision", tone: "warning" },
        { title: "Tax, returns & privacy", detail: "Legal and accounting review required before launch", state: "Pending review", tone: "warning" },
      ],
    },
    accessPolicy: {
      title: "Administrator security policy",
      description: "Two-factor authentication is mandatory for Admin and Super Admin roles.",
      roles: [
        { role: "Super Admin", scope: "Staff, platform settings, audit and all admin resources", twoFactor: "Required" },
        { role: "Admin", scope: "Assigned platform operations and approved resources", twoFactor: "Required" },
        { role: "Support Agent", scope: "Support tickets and customer conversations", twoFactor: "Policy review" },
        { role: "Catalog Reviewer", scope: "Product and brand review queue", twoFactor: "Policy review" },
      ],
    },
  },
  ar: {
    brand: "سوق سمارت",
    brandTagline: "سوق المنزل الذكي في مصر",
    portal: "لوحة الإدارة",
    workspace: "مساحة إدارة المنصة",
    preview: "نسخة معاينة · بيانات تجريبية فقط",
    adminName: "أحمد حسن",
    adminRole: "مدير عام",
    search: "ابحث عن الشركات والمنتجات والطلبات...",
    notifications: "الإشعارات",
    notificationsEmpty: "لا توجد إشعارات جديدة.",
    profile: "قائمة الحساب",
    language: "اللغة",
    nav: {
      shipments: "الشحنات",
      returns: "المرتجعات",
      refunds: "المبالغ المستردة",
      overview: "نظرة عامة", products: "المنتجات", companies: "الشركات", quotations: "عروض الأسعار",
      orders: "الطلبات", payments: "المدفوعات", access: "الصلاحيات والأدوار", support: "الدعم", settings: "الإعدادات",
    },
    common: {
      preview: "معاينة فقط", view: "عرض التفاصيل", review: "مراجعة", approve: "اعتماد", requestRevision: "طلب تعديل",
      resolve: "تحديد كمحلول", assign: "إسناد للمراجعة", requestInfo: "طلب معلومات", save: "حفظ التغييرات",
      cancel: "إلغاء", search: "ابحث في السجلات...", allStatuses: "كل الحالات", showing: "عرض",
      records: "سجلات", noResults: "لا توجد نتائج مطابقة للبحث.", status: "الحالة", reference: "المرجع",
      item: "العنصر", owner: "الشركة / المسؤول", updated: "آخر تحديث", value: "القيمة", actions: "الإجراءات",
      details: "تفاصيل السجل", activity: "آخر النشاطات", close: "إغلاق", sampleNotice: "الإجراءات تعدّل بيانات المعاينة المحلية فقط. لن يتم إرسال أي شيء أو تغيير بيانات المنصة الفعلية.",
      notConfigured: "غير مُعد", pendingApproval: "بانتظار الاعتماد", enabled: "مفعّل", disabled: "متوقف",
    },
    pages: {
      shipments: { title: "الشحنات", description: "متابعة الشحنات ومراجعة حالات التوصيل." },
      returns: { title: "المرتجعات", description: "فحص ومراجعة طلبات الإرجاع التجريبية." },
      refunds: { title: "المبالغ المستردة", description: "تجهيز مسودات مراجعة الاسترداد دون تحويل أي أموال." },
      overview: { title: "نظرة عامة على المنصة", description: "متابعة عمليات السوق وما يحتاج إلى اهتمام اليوم." },
      products: { title: "مراجعة المنتجات", description: "مراجعة المنتجات الجديدة والتعديلات المطلوبة قبل النشر." },
      companies: { title: "إدارة الشركات", description: "مراجعة طلبات الشركات والتحقق وأهلية البيع على المنصة." },
      quotations: { title: "طلبات عروض الأسعار", description: "متابعة طلبات العملاء وتنسيق الخطوة التشغيلية التالية." },
      orders: { title: "عمليات الطلبات", description: "متابعة طلبات السوق وتقدم تنفيذ الشركات البائعة." },
      payments: { title: "المدفوعات والتسويات", description: "مراجعة سجلات الدفع والمطابقة دون تنفيذ تحويلات مالية." },
      access: { title: "الصلاحيات والأدوار", description: "مراجعة صلاحيات الفريق وضوابط أمان حسابات الإدارة." },
      support: { title: "مركز الدعم", description: "متابعة طلبات العملاء والشركات حتى حلها." },
      settings: { title: "إعدادات المنصة", description: "مراجعة الإعدادات التشغيلية وإبقاء السياسات التجارية غير المعتمدة موقوفة." },
    },
    stats: [
      { label: "طلبات هذا الشهر", value: "1,284", delta: "+12.8%", note: "مقارنة بالشهر السابق" },
      { label: "الشركات النشطة", value: "86", delta: "+8", note: "شركات معتمدة" },
      { label: "مراجعات معلقة", value: "24", delta: "تحتاج متابعة", note: "منتجات وشركات" },
      { label: "تذاكر دعم مفتوحة", value: "18", delta: "6 عاجلة", note: "على مستوى المنصة" },
    ],
    chartTitle: "نشاط المنصة",
    chartSubtitle: "حجم الطلبات التوضيحي · آخر 7 أشهر",
    chartValue: "الطلبات المنفذة",
    months: ["يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"],
    activityTitle: "يحتاج إلى اهتمامك",
    activity: [
      { title: "طلب شركة بانتظار المراجعة", detail: "Aster Solutions · التحقق من الشركة", time: "منذ 12 دقيقة", tone: "warning" },
      { title: "طلب إضافة منتج جديد", detail: "مفتاح AVATTO · مراجعة الكتالوج", time: "منذ 38 دقيقة", tone: "info" },
      { title: "رفع إثبات دفع", detail: "الطلب SS-10248 · مراجعة تحويل بنكي", time: "منذ ساعة", tone: "success" },
    ],
    status: {
      pending: "بانتظار المراجعة", approved: "تم الاعتماد", revision: "يحتاج تعديلًا", active: "نشط", paused: "متوقف مؤقتًا",
      submitted: "تم الإرسال", progress: "قيد التنفيذ", quoted: "تم تقديم عرض", processing: "قيد التجهيز", shipped: "تم الشحن",
      delivered: "تم التسليم", failed: "متعثر", settled: "تمت التسوية", reconciliation: "مطابقة مالية", open: "مفتوح",
      resolved: "تم الحل", draft: "مسودة", disabled: "موقوف",
    },
    records: {
      shipments: [
        {"id": "SHP-1048", "title": "Hazer · SS-10248", "subtitle": "ناقل تجريبي · DEMO-1048", "owner": "Hazer Egypt", "date": "08 ديسمبر 2026", "status": "processing", "value": "معاينة فقط"},
        {"id": "SHP-1044", "title": "Hazer · SS-10244", "subtitle": "ناقل تجريبي · DEMO-1044", "owner": "Hazer Egypt", "date": "08 ديسمبر 2026", "status": "shipped", "value": "معاينة فقط"},
      ],
      returns: [
        {"id": "RET-1044", "title": "مفتاح ذكي · SS-10244", "subtitle": "بانتظار الفحص", "owner": "Hazer Egypt", "date": "08 ديسمبر 2026", "status": "pending", "value": "معاينة فقط"},
        {"id": "RET-1042", "title": "وحدة ذكية · طلب تجريبي", "subtitle": "الفحص جارٍ", "owner": "Hazer Egypt", "date": "08 ديسمبر 2026", "status": "progress", "value": "معاينة فقط"},
      ],
      refunds: [
        {"id": "RF-1044", "title": "مرتجع RET-1044", "subtitle": "الأهلية والقيمة تحتاج مراجعة", "owner": "Hazer Egypt", "date": "08 ديسمبر 2026", "status": "pending", "value": "معاينة فقط"},
        {"id": "RF-1040", "title": "مراجعة استرداد تجريبية", "subtitle": "مسودة فقط · دون تحويل", "owner": "Hazer Egypt", "date": "08 ديسمبر 2026", "status": "draft", "value": "معاينة فقط"},
      ],
      products: [
        { id: "PR-2081", title: "مفتاح AVATTO الذكي", subtitle: "AVT-TS-3G-BK · زيجبي 3 خطوط", owner: "AVATTO Egypt", date: "08 ديسمبر 2026", status: "pending", value: "3 إصدارات" },
        { id: "PR-2078", title: "وحدة Hazer الذكية", subtitle: "HZ-HUB-ZB · وحدة متعددة البروتوكولات", owner: "Hazer Egypt", date: "08 ديسمبر 2026", status: "pending", value: "إصداران" },
        { id: "PR-2071", title: "حساس حركة Nova", subtitle: "NV-SENSOR-PIR · زيجبي", owner: "Nova Technologies", date: "07 ديسمبر 2026", status: "revision", value: "إصدار واحد" },
        { id: "PR-2064", title: "كاميرا Delta داخلية", subtitle: "DL-CAM-2K · كاميرا 2K", owner: "Delta Smart", date: "06 ديسمبر 2026", status: "approved", value: "إصداران" },
      ],
      companies: [
        { id: "CO-014", title: "Aster Solutions", subtitle: "مورد أنظمة ذكية · القاهرة", owner: "Aster Solutions", date: "08 ديسمبر 2026", status: "pending", value: "مستندان" },
        { id: "CO-013", title: "Hazer Egypt", subtitle: "مورد منزل ذكي · القاهرة والجيزة", owner: "Hazer Egypt", date: "07 ديسمبر 2026", status: "active", value: "تم التحقق" },
        { id: "CO-012", title: "Delta Smart", subtitle: "الأمن والأتمتة الذكية", owner: "Delta Smart", date: "06 ديسمبر 2026", status: "revision", value: "مستند ناقص" },
        { id: "CO-011", title: "Nova Technologies", subtitle: "منتجات المنزل المتصل", owner: "Nova Technologies", date: "05 ديسمبر 2026", status: "paused", value: "البيع متوقف" },
      ],
      quotations: [
        { id: "SQ-1024", title: "شقة أحمد", subtitle: "شقة · 4 غرف · القاهرة الجديدة", owner: "Hazer Egypt", date: "08 ديسمبر 2026", status: "submitted", value: "AVATTO" },
        { id: "SQ-1023", title: "منزل سارة", subtitle: "فيلا · 6 غرف · الشيخ زايد", owner: "Aster Solutions", date: "07 ديسمبر 2026", status: "progress", value: "Aqara" },
        { id: "SQ-1022", title: "منزل عمر", subtitle: "شقة · 3 غرف · المعادي", owner: "غير محدد", date: "07 ديسمبر 2026", status: "pending", value: "العلامة مرنة" },
        { id: "SQ-1021", title: "فيلا ليلى", subtitle: "فيلا · أتمتة كاملة · 6 أكتوبر", owner: "Delta Smart", date: "06 ديسمبر 2026", status: "quoted", value: "Sonoff" },
      ],
      orders: [
        { id: "SS-10248", title: "أحمد محمود", subtitle: "طلب رئيسي · طلبان فرعيان لشركتين", owner: "Hazer Egypt + AVATTO Egypt", date: "08 ديسمبر 2026", status: "processing", value: "18,450 ج.م" },
        { id: "SS-10247", title: "سارة عادل", subtitle: "طلب رئيسي · طلب فرعي واحد", owner: "Aster Solutions", date: "07 ديسمبر 2026", status: "shipped", value: "9,820 ج.م" },
        { id: "SS-10244", title: "عمر حسن", subtitle: "طلب رئيسي · طلبان فرعيان لشركتين", owner: "Hazer Egypt + Delta Smart", date: "06 ديسمبر 2026", status: "delivered", value: "24,100 ج.م" },
        { id: "SS-10239", title: "مريم علي", subtitle: "طلب رئيسي · طلب فرعي واحد", owner: "Nova Technologies", date: "05 ديسمبر 2026", status: "failed", value: "4,650 ج.م" },
      ],
      payments: [
        { id: "PAY-5028", title: "إثبات تحويل بنكي", subtitle: "الطلب SS-10248 · مراجعة التحويل", owner: "أحمد محمود", date: "08 ديسمبر 2026", status: "pending", value: "18,450 ج.م" },
        { id: "PAY-5021", title: "دفع إلكتروني", subtitle: "الطلب SS-10247 · إشعار مزود الدفع", owner: "سارة عادل", date: "07 ديسمبر 2026", status: "settled", value: "9,820 ج.م" },
        { id: "SET-0182", title: "دفعة تسوية شركة", subtitle: "معاينة مطابقة · 4 معاملات", owner: "Aster Solutions", date: "06 ديسمبر 2026", status: "reconciliation", value: "31,600 ج.م" },
      ],
      access: [
        { id: "USR-001", title: "أحمد حسن", subtitle: "مدير عام · مالك المنصة", owner: "فريق المنصة", date: "08 ديسمبر 2026", status: "active", value: "المصادقة الثنائية إلزامية" },
        { id: "USR-004", title: "منى إبراهيم", subtitle: "مدير · العمليات", owner: "فريق المنصة", date: "07 ديسمبر 2026", status: "active", value: "المصادقة الثنائية إلزامية" },
        { id: "USR-008", title: "عمر فتحي", subtitle: "موظف دعم · الدعم", owner: "فريق المنصة", date: "06 ديسمبر 2026", status: "active", value: "صلاحيات محدودة" },
        { id: "USR-011", title: "سلمى نبيل", subtitle: "مراجع كتالوج · المنتجات", owner: "فريق المنصة", date: "05 ديسمبر 2026", status: "disabled", value: "الصلاحية موقوفة" },
      ],
      support: [
        { id: "TK-4018", title: "تحديث تتبع الطلب", subtitle: "العميل لا يرى شحنة الشركة البائعة", owner: "أحمد محمود", date: "08 ديسمبر 2026", status: "open", value: "أولوية مرتفعة" },
        { id: "TK-4014", title: "مراجعة مستندات الشركة", subtitle: "استفسار عن المستندات المطلوبة", owner: "Aster Solutions", date: "07 ديسمبر 2026", status: "progress", value: "أولوية عادية" },
        { id: "TK-4009", title: "تصحيح مواصفات منتج", subtitle: "طلب تحديث بيانات المنتج المشترك", owner: "AVATTO Egypt", date: "06 ديسمبر 2026", status: "resolved", value: "الكتالوج" },
      ],
      settings: [],
    } satisfies Record<AdminResourceSection, AdminRecord[]>,
    settings: {
      title: "ملخص الإعدادات",
      description: "السياسات التي تحتاج إلى قرار تجاري أو قانوني معتمد تظل غير مفعّلة.",
      groups: [
        { title: "هوية المنصة", detail: "اسم المنصة واللغات المدعومة والإعدادات الإقليمية", state: "مُعد", tone: "success" },
        { title: "قواعد العمولة", detail: "القواعد الافتراضية وتخصيص الشركة أو الفئة · النسب بانتظار الاعتماد", state: "غير مُعد", tone: "warning" },
        { title: "الاشتراكات والعروض", detail: "الباقات والمزايا والإعلانات", state: "موقوف لحين الاعتماد", tone: "warning" },
        { title: "المدفوعات والتسويات", detail: "اتفاقيات مزودي الدفع ونموذج التحصيل والمطابقة", state: "قرار مطلوب", tone: "warning" },
        { title: "الضرائب والإرجاع والخصوصية", detail: "مراجعة قانونية ومحاسبية مطلوبة قبل الإطلاق", state: "بانتظار المراجعة", tone: "warning" },
      ],
    },
    accessPolicy: {
      title: "سياسة أمان حسابات الإدارة",
      description: "المصادقة الثنائية إلزامية لحسابات المدير والمدير العام.",
      roles: [
        { role: "مدير عام", scope: "إدارة الموظفين وإعدادات المنصة وسجل التدقيق وكل موارد الإدارة", twoFactor: "إلزامي" },
        { role: "مدير", scope: "عمليات المنصة والموارد المصرح بها", twoFactor: "إلزامي" },
        { role: "موظف دعم", scope: "تذاكر الدعم ومحادثات العملاء", twoFactor: "مراجعة السياسة" },
        { role: "مراجع كتالوج", scope: "مراجعة المنتجات والعلامات التجارية", twoFactor: "مراجعة السياسة" },
      ],
    },
  },
} as const;

export const adminSectionIcons: Record<AdminSection, string> = {
  overview: "layout-dashboard", products: "package", companies: "building-2", quotations: "file-text",
  orders: "shopping-bag", payments: "wallet", access: "shield-check", support: "headset", settings: "settings",
  shipments: "truck",
  returns: "package",
  refunds: "wallet",
};

export const adminRecords = {
  en: adminCopy.en.records,
  ar: adminCopy.ar.records,
};

export function getAdminCopy(locale: AdminLocale) {
  return adminCopy[locale];
}

export function getAdminSectionTitle(locale: AdminLocale, section: AdminSection) {
  return adminCopy[locale].pages[section];
}

export function getAdminNav(locale: AdminLocale) {
  return (Object.keys(adminSectionIcons) as AdminSection[]).map((key) => ({
    key,
    label: adminCopy[locale].nav[key],
    icon: adminSectionIcons[key],
  }));
}
