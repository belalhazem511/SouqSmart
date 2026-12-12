// Demo imagery uses trusted local assets in /public only — no third-party hotlinks.
// Replace with licensed supplier assets before production.
const logos: Readonly<Record<string, string>> = {
  "Aura": "/images/demo/aura-fallback.svg",
  "AVATTO Egypt": "/images/demo/avatto-fallback.svg",
  "Aqara": "/images/demo/aqara-fallback.svg",
  "SONOFF": "/images/demo/sonoff-fallback.svg",
  "Shelly Egypt": "/images/demo/shelly-fallback.svg",
  "AVATTO": "/images/demo/avatto-fallback.svg",
  "Shelly": "/images/demo/shelly-fallback.svg",
};

export function getDemoMedia(src: string): string {
  return src;
}

export function getDemoLogo(name: string): string | undefined {
  return logos[name];
}
