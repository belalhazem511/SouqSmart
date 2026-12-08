import type { CompanyLocale, CompanyRecord, CompanyResourceSection, CompanySection } from "../types/company-portal.types";

export const companyCopy = {
  en: {
    brand: "SouqSmart",
    brandTagline: "Vendor workspace",
    portal: "Company Portal",
    workspace: "Hazer Egypt workspace",
    companyName: "Hazer Egypt",
    companyType: "Approved seller · Preview account",
    preview: "Preview workspace · Sample data only",
    accountMenu: "Company account",
    search: "Search requests, offers, orders...",
    notifications: "Notifications",
    notificationsEmpty: "You're all caught up.",
    language: "Language",
    nav: {
      shipments: "Shipments",
      returns: "Returns",
      overview: "Overview", requests: "Quotation requests", offers: "Offers", orders: "Orders",
      installation: "Installation", products: "Products & inventory", support: "Support", profile: "Company profile",
    },
    common: {
      preview: "Preview only", search: "Search records...", allStatuses: "All statuses", showing: "Showing", records: "records",
      noResults: "No records match your search.", reference: "Reference", item: "Request / item", customer: "Customer / project",
      date: "Updated", status: "Status", value: "Value", actions: "Actions", view: "View details", save: "Save changes",
      cancel: "Cancel", close: "Close", sampleNotice: "Actions update this local preview only. No customer, company, inventory or order data is changed on the live platform.",
      notAvailable: "Not available", enabled: "Enabled", disabled: "Disabled", draft: "Save draft", submit: "Submit preview",
    },
    pages: {
      shipments: { title: "Shipments", description: "Shipment tracking and fulfillment exceptions." },
      returns: { title: "Returns", description: "Inspect and review illustrative return requests." },
      overview: { title: "Company overview", description: "Your daily operations, incoming opportunities and fulfillment activity in one place." },
      requests: { title: "Quotation requests", description: "Review customer requirements and prepare a clear response for each assigned request." },
      offers: { title: "Your offers", description: "Prepare and track seller offers linked to the shared SouqSmart catalog." },
      orders: { title: "Sales orders", description: "Track your vendor sub-orders and update fulfillment progress." },
      installation: { title: "Installation services", description: "Installation access is separate from product selling and requires provider approval." },
      products: { title: "Products & inventory", description: "Manage your seller offers, prices and stock for existing catalog products." },
      support: { title: "Support center", description: "Keep your company conversations and operational support requests organized." },
      profile: { title: "Company profile", description: "Maintain public company details and submit legal changes for review." },
    },
    stats: [
      { label: "New quotation requests", value: "08", delta: "+3", note: "since yesterday" },
      { label: "Open vendor orders", value: "12", delta: "4 due soon", note: "fulfillment in progress" },
      { label: "Active product offers", value: "42", delta: "+5", note: "published in the catalog" },
      { label: "Low-stock alerts", value: "03", delta: "Review stock", note: "availability needs attention" },
    ],
    chartTitle: "Order activity",
    chartSubtitle: "Illustrative vendor orders · last 7 months",
    chartLegend: "Vendor orders",
    months: ["Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"],
    attentionTitle: "Your next actions",
    attention: [
      { title: "New quotation request", detail: "SQ-1024 · Ahmed Apartment · New Cairo", time: "12 min ago", tone: "warning" },
      { title: "Stock running low", detail: "AVATTO Touch Switch · 3-gang black", time: "35 min ago", tone: "danger" },
      { title: "Order ready for dispatch", detail: "VO-9021 · Sara Residence", time: "1 hour ago", tone: "success" },
    ],
    status: {
      pending: "Pending review", submitted: "Submitted", draft: "Draft", quoted: "Offer sent", progress: "In progress",
      processing: "Preparing", shipped: "Shipped", delivered: "Delivered", scheduled: "Scheduled", completed: "Completed",
      active: "Active", paused: "Paused", lowStock: "Low stock", open: "Open", resolved: "Resolved", revision: "Needs revision",
    },
    records: {
      shipments: [
        {"id": "SHP-1048", "title": "Hazer · SS-10248", "subtitle": "Demo carrier · DEMO-1048", "customer": "Demo customer", "date": "08 Dec 2026", "status": "processing", "value": "Preview only"},
        {"id": "SHP-1044", "title": "Hazer · SS-10244", "subtitle": "Demo carrier · DEMO-1044", "customer": "Demo customer", "date": "08 Dec 2026", "status": "shipped", "value": "Preview only"},
      ],
      returns: [
        {"id": "RET-1044", "title": "Smart switch · SS-10244", "subtitle": "Inspection pending", "customer": "Demo customer", "date": "08 Dec 2026", "status": "pending", "value": "Preview only"},
        {"id": "RET-1042", "title": "Smart hub · demo order", "subtitle": "Inspection in progress", "customer": "Demo customer", "date": "08 Dec 2026", "status": "progress", "value": "Preview only"},
      ],
      requests: [
        { id: "SQ-1024", title: "Ahmed Apartment", subtitle: "Apartment · 4 rooms · AVATTO requested", customer: "Ahmed Mahmoud", date: "08 Dec 2026", status: "submitted", value: "New Cairo" },
        { id: "SQ-1020", title: "Mariam Residence", subtitle: "Villa · 5 rooms · Brand flexible", customer: "Mariam Ali", date: "07 Dec 2026", status: "pending", value: "Sheikh Zayed" },
        { id: "SQ-1017", title: "Omar Home", subtitle: "Apartment · 3 rooms · Lighting & curtains", customer: "Omar Hassan", date: "06 Dec 2026", status: "progress", value: "Maadi" },
        { id: "SQ-1012", title: "Laila Villa", subtitle: "Villa · Full automation · Aqara", customer: "Laila Nabil", date: "05 Dec 2026", status: "quoted", value: "6th October" },
      ],
      offers: [
        { id: "OF-108", title: "Ahmed Apartment · v1", subtitle: "SQ-1024 · 4 product lines", customer: "Ahmed Mahmoud", date: "08 Dec 2026", status: "draft", value: "EGP 28,500" },
        { id: "OF-106", title: "Omar Home · v2", subtitle: "SQ-1017 · Revised offer", customer: "Omar Hassan", date: "07 Dec 2026", status: "quoted", value: "EGP 16,200" },
        { id: "OF-103", title: "Laila Villa · v1", subtitle: "SQ-1012 · 6 product lines", customer: "Laila Nabil", date: "05 Dec 2026", status: "submitted", value: "EGP 42,800" },
      ],
      orders: [
        { id: "VO-9021", title: "Sara Residence", subtitle: "3 items · AVATTO switches & sensors", customer: "Sara Adel", date: "08 Dec 2026", status: "processing", value: "EGP 18,450" },
        { id: "VO-9018", title: "Ahmed Apartment", subtitle: "2 items · Smart hub & switch", customer: "Ahmed Mahmoud", date: "07 Dec 2026", status: "shipped", value: "EGP 9,820" },
        { id: "VO-9012", title: "Omar Home", subtitle: "5 items · Lighting package", customer: "Omar Hassan", date: "06 Dec 2026", status: "delivered", value: "EGP 24,100" },
      ],
      installation: [
        { id: "IN-402", title: "Omar Villa", subtitle: "Installation request · 6th October", customer: "Omar Hassan", date: "09 Dec 2026 · 10:00 AM", status: "scheduled", value: "Provider approval required" },
        { id: "IN-399", title: "Sara Residence", subtitle: "Installation request · Sheikh Zayed", customer: "Sara Adel", date: "10 Dec 2026 · 01:00 PM", status: "pending", value: "Provider approval required" },
      ],
      products: [
        { id: "HZ-SW-3G-BK", title: "Hazer Touch Switch", subtitle: "3-gang · Zigbee · Black", customer: "AVATTO shared catalog", date: "08 Dec 2026", status: "active", value: "EGP 1,450 · 24 units" },
        { id: "HZ-HUB-ZB", title: "Hazer Smart Hub", subtitle: "Multi-protocol · Zigbee / Wi-Fi", customer: "Shared catalog", date: "07 Dec 2026", status: "lowStock", value: "EGP 2,850 · 3 units" },
        { id: "HZ-SENSOR-PIR", title: "Motion Sensor", subtitle: "Indoor · Zigbee", customer: "Shared catalog", date: "06 Dec 2026", status: "active", value: "EGP 650 · 18 units" },
        { id: "HZ-CAM-2K", title: "Indoor Camera 2K", subtitle: "Wi-Fi · PTZ", customer: "Shared catalog", date: "05 Dec 2026", status: "paused", value: "EGP 1,950 · 0 units" },
      ],
      support: [
        { id: "TK-208", title: "Delivery status clarification", subtitle: "Vendor order VO-9021", customer: "Sara Adel", date: "08 Dec 2026", status: "open", value: "Order operations" },
        { id: "TK-204", title: "Catalog offer update", subtitle: "Request to update product media", customer: "SouqSmart Catalog Team", date: "07 Dec 2026", status: "progress", value: "Catalog" },
        { id: "TK-199", title: "Company document question", subtitle: "Verification requirements", customer: "SouqSmart Support", date: "05 Dec 2026", status: "resolved", value: "Verification" },
      ],
      profile: [],
    } satisfies Record<CompanyResourceSection, CompanyRecord[]>,
    profile: {
      legalTitle: "Legal information",
      legalDescription: "Legal identity changes require review before they become effective.",
      generalTitle: "Public company details",
      generalDescription: "General profile edits can be saved directly in the live workflow once connected.",
      companyName: "Hazer Egypt",
      supportedBrands: ["AVATTO", "Hazer"],
      companyActivities: ["Smart home devices", "Home automation"],
      publicName: "Hazer Smart Home",
      email: "vendor@example.test",
      phone: "+20 100 000 0000",
      address: "New Cairo, Cairo, Egypt",
      legalName: "Hazer Smart Systems LLC",
      taxId: "Pending verification",
      sellingTitle: "Selling status",
      sellingDescription: "You can pause new sales temporarily. Existing order obligations remain visible.",
      pauseSales: "Pause selling",
      resumeSales: "Resume selling",
      installTitle: "Installation provider status",
      installDescription: "Product selling does not automatically authorize installation services.",
      installState: "Separate approval required",
    },
    installGate: {
      title: "Installation access is not enabled",
      description: "Your company can sell products after vendor approval. Offering installation services requires a separate provider review and authorization.",
      items: ["Provider eligibility review", "Service coverage and capability verification", "Authorized installation team and scheduling setup"],
    },
  },
  ar: {
    brand: "سوق سمارت",
    brandTagline: "بوابة الشركات البائعة",
    portal: "بوابة الشركة",
    workspace: "مساحة Hazer Egypt",
    companyName: "Hazer Egypt",
    companyType: "بائع معتمد · حساب معاينة",
    preview: "نسخة معاينة · بيانات تجريبية فقط",
    accountMenu: "حساب الشركة",
    search: "ابحث عن الطلبات والعروض وأوامر البيع...",
    notifications: "الإشعارات",
    notificationsEmpty: "لا توجد إشعارات جديدة.",
    language: "اللغة",
    nav: {
      shipments: "الشحنات",
      returns: "المرتجعات",
      overview: "نظرة عامة", requests: "طلبات عروض الأسعار", offers: "العروض", orders: "الطلبات",
      installation: "التركيب", products: "المنتجات والمخزون", support: "الدعم", profile: "ملف الشركة",
    },
    common: {
      preview: "معاينة فقط", search: "ابحث في السجلات...", allStatuses: "كل الحالات", showing: "عرض", records: "سجلات",
      noResults: "لا توجد نتائج مطابقة للبحث.", reference: "المرجع", item: "الطلب / العنصر", customer: "العميل / المشروع",
      date: "آخر تحديث", status: "الحالة", value: "القيمة", actions: "الإجراءات", view: "عرض التفاصيل", save: "حفظ التغييرات",
      cancel: "إلغاء", close: "إغلاق", sampleNotice: "الإجراءات تعدّل بيانات المعاينة المحلية فقط. لن يتم تغيير بيانات العملاء أو الشركة أو المخزون أو الطلبات الفعلية.",
      notAvailable: "غير متاح", enabled: "مفعّل", disabled: "متوقف", draft: "حفظ كمسودة", submit: "إرسال المعاينة",
    },
    pages: {
      shipments: { title: "الشحنات", description: "متابعة الشحنات ومراجعة حالات التوصيل." },
      returns: { title: "المرتجعات", description: "فحص ومراجعة طلبات الإرجاع التجريبية." },
      overview: { title: "نظرة عامة على الشركة", description: "عملياتك اليومية والفرص الواردة ومتابعة تنفيذ الطلبات في مكان واحد." },
      requests: { title: "طلبات عروض الأسعار", description: "راجع متطلبات العملاء وجهّز ردًا واضحًا لكل طلب مُسند إلى شركتك." },
      offers: { title: "عروض شركتك", description: "جهّز وتابع عروض البائع المرتبطة بكتالوج سوق سمارت المشترك." },
      orders: { title: "طلبات البيع", description: "تابع الطلبات الفرعية الخاصة بشركتك وحدّث تقدم التنفيذ." },
      installation: { title: "خدمات التركيب", description: "صلاحية التركيب منفصلة عن بيع المنتجات وتتطلب اعتمادًا كمقدم خدمة." },
      products: { title: "المنتجات والمخزون", description: "أدر عروض شركتك وأسعارها ومخزونها للمنتجات الموجودة في الكتالوج." },
      support: { title: "مركز الدعم", description: "نظّم محادثات الشركة وطلبات الدعم التشغيلية." },
      profile: { title: "ملف الشركة", description: "حدّث البيانات العامة وقدم التغييرات القانونية للمراجعة." },
    },
    stats: [
      { label: "طلبات عروض أسعار جديدة", value: "08", delta: "+3", note: "منذ أمس" },
      { label: "طلبات بيع مفتوحة", value: "12", delta: "4 قريبة الاستحقاق", note: "قيد التنفيذ" },
      { label: "عروض منتجات نشطة", value: "42", delta: "+5", note: "منشورة في الكتالوج" },
      { label: "تنبيهات مخزون منخفض", value: "03", delta: "راجع المخزون", note: "التوفر يحتاج متابعة" },
    ],
    chartTitle: "نشاط الطلبات",
    chartSubtitle: "طلبات الشركة التوضيحية · آخر 7 أشهر",
    chartLegend: "طلبات الشركة",
    months: ["يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"],
    attentionTitle: "خطواتك التالية",
    attention: [
      { title: "طلب عرض سعر جديد", detail: "SQ-1024 · شقة أحمد · القاهرة الجديدة", time: "منذ 12 دقيقة", tone: "warning" },
      { title: "المخزون أوشك على النفاد", detail: "مفتاح AVATTO · أسود 3 خطوط", time: "منذ 35 دقيقة", tone: "danger" },
      { title: "طلب جاهز للشحن", detail: "VO-9021 · منزل سارة", time: "منذ ساعة", tone: "success" },
    ],
    status: {
      pending: "بانتظار المراجعة", submitted: "تم الإرسال", draft: "مسودة", quoted: "تم إرسال العرض", progress: "قيد التنفيذ",
      processing: "قيد التجهيز", shipped: "تم الشحن", delivered: "تم التسليم", scheduled: "مجدول", completed: "مكتمل",
      active: "نشط", paused: "متوقف", lowStock: "مخزون منخفض", open: "مفتوح", resolved: "تم الحل", revision: "يحتاج تعديلًا",
    },
    records: {
      shipments: [
        {"id": "SHP-1048", "title": "Hazer · SS-10248", "subtitle": "ناقل تجريبي · DEMO-1048", "customer": "عميل تجريبي", "date": "08 ديسمبر 2026", "status": "processing", "value": "معاينة فقط"},
        {"id": "SHP-1044", "title": "Hazer · SS-10244", "subtitle": "ناقل تجريبي · DEMO-1044", "customer": "عميل تجريبي", "date": "08 ديسمبر 2026", "status": "shipped", "value": "معاينة فقط"},
      ],
      returns: [
        {"id": "RET-1044", "title": "مفتاح ذكي · SS-10244", "subtitle": "بانتظار الفحص", "customer": "عميل تجريبي", "date": "08 ديسمبر 2026", "status": "pending", "value": "معاينة فقط"},
        {"id": "RET-1042", "title": "وحدة ذكية · طلب تجريبي", "subtitle": "الفحص جارٍ", "customer": "عميل تجريبي", "date": "08 ديسمبر 2026", "status": "progress", "value": "معاينة فقط"},
      ],
      requests: [
        { id: "SQ-1024", title: "شقة أحمد", subtitle: "شقة · 4 غرف · العلامة المطلوبة AVATTO", customer: "أحمد محمود", date: "08 ديسمبر 2026", status: "submitted", value: "القاهرة الجديدة" },
        { id: "SQ-1020", title: "منزل مريم", subtitle: "فيلا · 5 غرف · العلامة مرنة", customer: "مريم علي", date: "07 ديسمبر 2026", status: "pending", value: "الشيخ زايد" },
        { id: "SQ-1017", title: "منزل عمر", subtitle: "شقة · 3 غرف · إضاءة وستائر", customer: "عمر حسن", date: "06 ديسمبر 2026", status: "progress", value: "المعادي" },
        { id: "SQ-1012", title: "فيلا ليلى", subtitle: "فيلا · أتمتة كاملة · Aqara", customer: "ليلى نبيل", date: "05 ديسمبر 2026", status: "quoted", value: "6 أكتوبر" },
      ],
      offers: [
        { id: "OF-108", title: "شقة أحمد · إصدار 1", subtitle: "SQ-1024 · 4 بنود منتجات", customer: "أحمد محمود", date: "08 ديسمبر 2026", status: "draft", value: "28,500 ج.م" },
        { id: "OF-106", title: "منزل عمر · إصدار 2", subtitle: "SQ-1017 · عرض معدل", customer: "عمر حسن", date: "07 ديسمبر 2026", status: "quoted", value: "16,200 ج.م" },
        { id: "OF-103", title: "فيلا ليلى · إصدار 1", subtitle: "SQ-1012 · 6 بنود منتجات", customer: "ليلى نبيل", date: "05 ديسمبر 2026", status: "submitted", value: "42,800 ج.م" },
      ],
      orders: [
        { id: "VO-9021", title: "منزل سارة", subtitle: "3 منتجات · مفاتيح وحساسات AVATTO", customer: "سارة عادل", date: "08 ديسمبر 2026", status: "processing", value: "18,450 ج.م" },
        { id: "VO-9018", title: "شقة أحمد", subtitle: "منتجان · وحدة تحكم ومفتاح", customer: "أحمد محمود", date: "07 ديسمبر 2026", status: "shipped", value: "9,820 ج.م" },
        { id: "VO-9012", title: "منزل عمر", subtitle: "5 منتجات · باقة إضاءة", customer: "عمر حسن", date: "06 ديسمبر 2026", status: "delivered", value: "24,100 ج.م" },
      ],
      installation: [
        { id: "IN-402", title: "فيلا عمر", subtitle: "طلب تركيب · 6 أكتوبر", customer: "عمر حسن", date: "09 ديسمبر 2026 · 10:00 صباحًا", status: "scheduled", value: "يتطلب اعتماد مقدم الخدمة" },
        { id: "IN-399", title: "منزل سارة", subtitle: "طلب تركيب · الشيخ زايد", customer: "سارة عادل", date: "10 ديسمبر 2026 · 01:00 ظهرًا", status: "pending", value: "يتطلب اعتماد مقدم الخدمة" },
      ],
      products: [
        { id: "HZ-SW-3G-BK", title: "مفتاح Hazer الذكي", subtitle: "3 خطوط · زيجبي · أسود", customer: "كتالوج AVATTO المشترك", date: "08 ديسمبر 2026", status: "active", value: "1,450 ج.م · 24 قطعة" },
        { id: "HZ-HUB-ZB", title: "وحدة Hazer الذكية", subtitle: "متعددة البروتوكولات · زيجبي وواي فاي", customer: "الكتالوج المشترك", date: "07 ديسمبر 2026", status: "lowStock", value: "2,850 ج.م · 3 قطع" },
        { id: "HZ-SENSOR-PIR", title: "حساس حركة", subtitle: "داخلي · زيجبي", customer: "الكتالوج المشترك", date: "06 ديسمبر 2026", status: "active", value: "650 ج.م · 18 قطعة" },
        { id: "HZ-CAM-2K", title: "كاميرا داخلية 2K", subtitle: "واي فاي · متحركة", customer: "الكتالوج المشترك", date: "05 ديسمبر 2026", status: "paused", value: "1,950 ج.م · 0 قطعة" },
      ],
      support: [
        { id: "TK-208", title: "استفسار عن حالة التوصيل", subtitle: "طلب البيع VO-9021", customer: "سارة عادل", date: "08 ديسمبر 2026", status: "open", value: "عمليات الطلبات" },
        { id: "TK-204", title: "تحديث عرض في الكتالوج", subtitle: "طلب تحديث صور المنتج", customer: "فريق كتالوج سوق سمارت", date: "07 ديسمبر 2026", status: "progress", value: "الكتالوج" },
        { id: "TK-199", title: "استفسار عن مستندات الشركة", subtitle: "متطلبات التحقق", customer: "دعم سوق سمارت", date: "05 ديسمبر 2026", status: "resolved", value: "التحقق" },
      ],
      profile: [],
    } satisfies Record<CompanyResourceSection, CompanyRecord[]>,
    profile: {
      legalTitle: "البيانات القانونية",
      legalDescription: "تغييرات الهوية القانونية تحتاج إلى مراجعة قبل اعتمادها.",
      generalTitle: "البيانات العامة للشركة",
      generalDescription: "يمكن حفظ تعديلات الملف العام مباشرة عند ربط النظام الفعلي.",
      companyName: "Hazer Egypt",
      supportedBrands: ["AVATTO", "Hazer"],
      companyActivities: ["أجهزة المنزل الذكي", "أتمتة المنازل"],
      publicName: "Hazer Smart Home",
      email: "vendor@example.test",
      phone: "+20 100 000 0000",
      address: "القاهرة الجديدة، القاهرة، مصر",
      legalName: "Hazer Smart Systems LLC",
      taxId: "بانتظار التحقق",
      sellingTitle: "حالة البيع",
      sellingDescription: "يمكنك إيقاف استقبال مبيعات جديدة مؤقتًا. تظل التزامات الطلبات الحالية ظاهرة.",
      pauseSales: "إيقاف البيع مؤقتًا",
      resumeSales: "استئناف البيع",
      installTitle: "حالة اعتماد مقدم التركيب",
      installDescription: "بيع المنتجات لا يمنح تلقائيًا صلاحية تقديم خدمات التركيب.",
      installState: "يتطلب اعتمادًا منفصلًا",
    },
    installGate: {
      title: "خدمات التركيب غير مفعّلة",
      description: "يمكن لشركتك بيع المنتجات بعد الاعتماد كبائع. تقديم خدمات التركيب يحتاج إلى مراجعة واعتماد منفصل كمقدم خدمة.",
      items: ["مراجعة أهلية مقدم الخدمة", "التحقق من نطاق التغطية والقدرات الفنية", "إعداد فريق تركيب معتمد وجدولة المواعيد"],
    },
  },
} as const;

export const companySectionIcons: Record<CompanySection, string> = {
  overview: "layout-dashboard", requests: "file-text", offers: "clipboard-list", orders: "shopping-bag",
  installation: "truck", products: "package", support: "headset", profile: "building-2",
  shipments: "truck",
  returns: "package",
};

export const companyRecords = {
  en: companyCopy.en.records,
  ar: companyCopy.ar.records,
};

export function getCompanyCopy(locale: CompanyLocale) {
  return companyCopy[locale];
}

export function getCompanySectionTitle(locale: CompanyLocale, section: CompanySection) {
  return companyCopy[locale].pages[section];
}

export function getCompanyNav(locale: CompanyLocale) {
  return (Object.keys(companySectionIcons) as CompanySection[]).map((key) => ({
    key,
    label: companyCopy[locale].nav[key],
    icon: companySectionIcons[key],
  }));
}
