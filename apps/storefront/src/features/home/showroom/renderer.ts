import * as T from "three";
import { buildVilla } from "./villa";
import { initialSettings, type HomeSettings } from "./settings";
import { buildDevice } from "./devices";

export function createViewer(canvas: HTMLCanvasElement, product?: string) {
  const renderer = new T.WebGLRenderer({
    canvas,
    antialias: true,
    alpha: true,
    powerPreference: "low-power",
  });
  const scene = new T.Scene();
  const camera = new T.OrthographicCamera(-1, 1, 1, -1, 0.1, 100);
  const model = new T.Group();
  scene.add(model);
  const update = product ? undefined : buildVilla(model);
  const animateDevice = product ? buildDevice(model, product) : undefined;
  let effect = 0,
    effectTarget = 0;
  const ambient = new T.HemisphereLight(0xe5f4ff, 0x7d95ad, product ? 1.72 : 1);
  scene.add(ambient);
  const key = new T.DirectionalLight(0xfff1db, 2.1);
  key.position.set(-5, 9, 6);
  scene.add(key);
  const rim = new T.DirectionalLight(0x90cfff, 2.4);
  rim.position.set(4, 5, -5);
  scene.add(rim);
  if (!product) {
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = T.PCFShadowMap;
    renderer.shadowMap.autoUpdate = false;
    renderer.shadowMap.needsUpdate = true;
    key.castShadow = true;
    key.shadow.mapSize.set(1024, 1024);
    Object.assign(key.shadow.camera, {
      left: -8,
      right: 8,
      bottom: -8,
      top: 8,
      near: 0.1,
      far: 32,
    });
    key.shadow.camera.updateProjectionMatrix();
    key.shadow.normalBias = 0.025;
    key.shadow.bias = -0.0006;
    model.traverse((mesh) => {
      if (mesh instanceof T.Mesh && !mesh.material.transparent) {
        mesh.castShadow = true;
        mesh.receiveShadow = true;
      }
    });
  }
  const reduce = matchMedia("(prefers-reduced-motion: reduce)");
  let yaw = product ? -0.4 : 0.43,
    pitch = product ? 0.12 : 0.32;
  let targetYaw = yaw,
    targetPitch = pitch,
    frame = 0;
  const values = { light: 1, curtains: 0, entry: 0 };
  let target = initialSettings;
  let visible = false;
  if (!reduce.matches) yaw -= product ? 0.85 : 0.55;
  let lastFrame = 0;
  let offset = 0;
  function render(now: number) {
    frame = 0;
    const seconds = lastFrame ? Math.min(0.06, (now - lastFrame) / 1000) : 0.016;
    lastFrame = now;
    const speed = reduce.matches ? 1 : 1 - Math.exp(-seconds * 8);
    yaw += (targetYaw + offset - yaw) * speed;
    pitch += (targetPitch - pitch) * speed;
    const center = product ? 0 : 2.02;
    camera.position.set(
      18 * Math.sin(yaw) * Math.cos(pitch),
      center + 18 * Math.sin(pitch),
      18 * Math.cos(yaw) * Math.cos(pitch),
    );
    camera.lookAt(0, center, 0);
    let diff = Math.abs(targetYaw + offset - yaw) + Math.abs(targetPitch - pitch);
    for (const k of Object.keys(values) as (keyof HomeSettings)[]) {
      const goal = Number(target[k]);
      values[k] += (goal - values[k]) * speed;
      diff += Math.abs(goal - values[k]);
    }
    if (!product) {
      ambient.intensity = 0.28 + 0.54 * values.light;
      key.intensity = 0.68 + values.light * 0.89;
      rim.intensity = 1.55;
      renderer.shadowMap.needsUpdate =
        Math.abs(values.entry - Number(target.entry)) > 0.001 || renderer.shadowMap.needsUpdate;
    }
    effect += (effectTarget - effect) * speed;
    diff += Math.abs(effectTarget - effect);
    animateDevice?.(effect);
    update?.(values);
    renderer.render(scene, camera);
    canvas.dataset.ready = "true";
    if (diff > 0.001) draw();
  }
  function draw() {
    if (visible && !frame) frame = requestAnimationFrame(render);
  }
  const resize = new ResizeObserver(() => {
    const w = canvas.clientWidth,
      h = canvas.clientHeight;
    if (!w || !h) return;
    renderer.setPixelRatio(Math.min(window.devicePixelRatio, 1.65));
    renderer.setSize(w, h, false);
    const half = Math.max(product ? 2.48 : 4.88, ((product ? 2.43 : 7.28) * h) / w);
    camera.left = (-half * w) / h;
    camera.right = -camera.left;
    camera.top = half;
    camera.bottom = -half;
    camera.updateProjectionMatrix();
    draw();
  });
  const observer = new IntersectionObserver(([entry]) => {
    visible = entry.isIntersecting;
    draw();
  });
  resize.observe(canvas);
  observer.observe(canvas);
  function rotate(horizontal: number, vertical = 0) {
    offset = 0;
    targetYaw += horizontal;
    targetPitch = T.MathUtils.clamp(
      targetPitch + vertical,
      product ? -0.9 : 0.13,
      product ? 0.9 : 0.58,
    );
    draw();
  }
  let drag: { x: number; y: number; id: number } | null = null;
  function pointerDown(e: PointerEvent) {
    if (e.button !== 0) return;
    canvas.setPointerCapture(e.pointerId);
    drag = { x: e.clientX, y: e.clientY, id: e.pointerId };
  }
  function pointerMove(e: PointerEvent) {
    if (!drag && !product && e.pointerType === "mouse" && !reduce.matches) {
      offset = (e.offsetX / canvas.clientWidth - 0.5) * 0.36;
      draw();
      return;
    }
    if (!drag || drag.id !== e.pointerId) return;
    rotate((drag.x - e.clientX) * 0.011, (e.clientY - drag.y) * 0.006);
    drag.x = e.clientX;
    drag.y = e.clientY;
  }
  function end() {
    drag = null;
  }
  const events = new AbortController();
  canvas.addEventListener(
    "pointerleave",
    () => {
      offset = 0;
      draw();
    },
    { signal: events.signal },
  );
  canvas.addEventListener("pointerdown", pointerDown, { signal: events.signal });
  canvas.addEventListener("pointermove", pointerMove, { signal: events.signal });
  canvas.addEventListener("lostpointercapture", end, { signal: events.signal });
  return {
    rotate,
    toggle() {
      effectTarget = 1 - effectTarget;
      draw();
    },
    reset() {
      targetYaw = product ? -0.4 : 0.43;
      targetPitch = product ? 0.12 : 0.32;
      draw();
    },
    change(settings: HomeSettings) {
      if (target.entry !== settings.entry || target.curtains !== settings.curtains)
        renderer.shadowMap.needsUpdate = true;
      target = settings;
      draw();
    },
    dispose() {
      visible = false;
      cancelAnimationFrame(frame);
      observer.disconnect();
      resize.disconnect();
      events.abort();
      scene.traverse((node) => {
        if (node instanceof T.Mesh) {
          node.geometry.dispose();
          node.material.dispose();
        }
      });
      key.shadow.dispose();
      renderer.dispose();
      renderer.forceContextLoss();
    },
  };
}
