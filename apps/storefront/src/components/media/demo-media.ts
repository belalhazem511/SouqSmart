// Demo only: original web image URLs; local files are fallback assets, not exact SKU verification.
// Confirm supplier permission and replace with licensed local assets before production.
const media: Readonly<Record<string, string>> = {
  "/images/products/smart-switch.svg": "https://image.alza.cz/products/AVT026a/AVT026a.jpg",
  "/images/products/rgb-bulb.svg": "https://dinomarket.in.ua/image/cache/catalog/1111/aaabnew/AAAAANEW/24C/51-Mc57%2BmoL._AC_SL1500_-1000x1000.jpg",
  "/images/products/indoor-camera.svg": "https://www.techry.com.au/cdn/shop/products/438516cbf45258b224b2e4b7dd492e86405be0c1_Aqara_CH_H03_Camera_Hub_Hero_1.jpg?v=1662011621&width=1024",
  "/images/products/smart-lock.svg": "https://www.aqarastore.com.au/cdn/shop/files/32.png?v=1690859982",
  "/images/products/smart-motion-sensor.svg": "https://cdn1.botland.de/123440-large_default/shelly-blu-motion-bewegungssensor-bluetooth.jpg",
  "/images/products/smart-curtain-motor.svg": "https://blog-cdn.athom.com/uploads/2024/07/aqara-curtain-driver-e1.png",
  "/images/products/smart-home-hub.svg": "https://assets.northerntool.com/cdn-cgi/image/fit%3Dscale-down%2Cwidth%3D2000/products/629/images/6299699.jpg",
  "/images/products/video-doorbell.svg": "https://cdn.store-assets.com/s/1002792/i/77639747.png?width=1024",
  "/images/home/products/switch.webp": "https://image.alza.cz/products/AVT026a/AVT026a.jpg",
  "/images/home/products/bulb.webp": "https://dinomarket.in.ua/image/cache/catalog/1111/aaabnew/AAAAANEW/24C/51-Mc57%2BmoL._AC_SL1500_-1000x1000.jpg",
  "/images/home/products/camera.webp": "https://www.techry.com.au/cdn/shop/products/438516cbf45258b224b2e4b7dd492e86405be0c1_Aqara_CH_H03_Camera_Hub_Hero_1.jpg?v=1662011621&width=1024",
  "/images/home/products/lock.webp": "https://www.aqarastore.com.au/cdn/shop/files/32.png?v=1690859982",
  "/images/home/categories/switches.webp": "https://image.alza.cz/products/AVT026a/AVT026a.jpg",
  "/images/home/categories/lighting.webp": "https://dinomarket.in.ua/image/cache/catalog/1111/aaabnew/AAAAANEW/24C/51-Mc57%2BmoL._AC_SL1500_-1000x1000.jpg",
  "/images/home/categories/curtains.webp": "https://blog-cdn.athom.com/uploads/2024/07/aqara-curtain-driver-e1.png",
  "/images/home/categories/sensors.webp": "https://cdn1.botland.de/123440-large_default/shelly-blu-motion-bewegungssensor-bluetooth.jpg",
  "/images/home/categories/security.webp": "https://www.techry.com.au/cdn/shop/products/438516cbf45258b224b2e4b7dd492e86405be0c1_Aqara_CH_H03_Camera_Hub_Hero_1.jpg?v=1662011621&width=1024",
  "/images/home/categories/hubs.webp": "https://assets.northerntool.com/cdn-cgi/image/fit%3Dscale-down%2Cwidth%3D2000/products/629/images/6299699.jpg",
  "/images/demo/aura-fallback.svg": "https://images.wuzzuf-data.net/files/company_logo/260114983695a36d65862f-og.png",
  "/images/demo/avatto-fallback.svg": "https://i.pepita.hu/images/product/25400469/avatto-ts60-eu-w2-intelligens-villanykapcsolo_163198867_500x500.jpg",
  "/images/demo/aqara-fallback.svg": "https://prod-cdn.prod.asbis.io/s3size/el%3At/f%3Awebp/rt%3Afill/plain/s3%3A/cms/product/8e/c7/8ec79c0d718c555b44521bce10ec3469/group_1211654_13.webp",
  "/images/demo/sonoff-fallback.svg": "https://drive.ifa-berlin.com/drive/2026/08/_cache/51db3bbb69466b95fa550079f9c74fda_d594480c6710a4d342b11f8615a1a6cc.png.webp",
  "/images/demo/shelly-fallback.svg": "https://www.secomp.ch/thumbor/heVSPVBSVsGMBzbggpyoUPeLcC0%3D/fit-in/1000x750/filters%3Acachevalid%282025-03-31T16%3A37%3A46.693600%29%3Astrip_icc%28%29%3Astrip_exif%28%29/cms_secch/cms/ueber_uns/markenwelt/hersteller_logos/shelly-quad.png"
};

const logos: Readonly<Record<string, string>> = {
  "Aura": "/images/demo/aura-fallback.svg",
  "AVATTO Egypt": "/images/demo/avatto-fallback.svg",
  "Aqara": "/images/demo/aqara-fallback.svg",
  "SONOFF": "/images/demo/sonoff-fallback.svg",
  "Shelly Egypt": "/images/demo/shelly-fallback.svg",
  "AVATTO": "/images/demo/avatto-fallback.svg",
  "Shelly": "/images/demo/shelly-fallback.svg"
};

export function getDemoMedia(src: string): string {
  return media[src] ?? src;
}

export function getDemoLogo(name: string): string | undefined {
  return logos[name];
}
