import * as T from "three";
import { parts, glow, metal } from "./geometry";

// Illustrative models for the four featured products.
export function buildDevice(root: T.Group, slug: string) {
  const { box, cylinder, ball, mesh } = parts(root);
  const black = metal("#151d2a"),
    white = "#edf3ff",
    blue = glow("#44d4ff");
  if (slug === "avatto-3-gang-smart-switch") {
    box(0, 0, -0.24, 1.66, 1.66, 0.49, black, 0.11);
    box(0, 0, 0.015, 3.15, 3.15, 0.19, metal("#747f90"), 0.085);
    box(0, 0, 0.108, 3.12, 3.12, 0.08, black, 0.04);
    for (let i = -1; i <= 1; i++) {
      mesh(new T.TorusGeometry(0.23, 0.018, 12, 64), blue, 0.89 * i, 0, 0.161);
      box(0.89 * i, -0.47, 0.165, 0.14, 0.02, 0.012, blue);
    }
    box(0, 1.16, 0.156, 0.06, 0.06, 0.016, blue, 0.007);
    return (amount: number) =>
      blue.color.setRGB(0.03 + 0.97 * amount, 0.66 - 0.14 * amount, 1 - 0.92 * amount);
  } else if (slug === "rgb-smart-bulb-10w") {
    const colors = [
      new T.Color("#ffad44"),
      new T.Color("#f456cb"),
      new T.Color("#638aff"),
      new T.Color("#64fdeb"),
    ];
    const globe = ball(
      0,
      0.74,
      0,
      1.06,
      1.06,
      1.06,
      new T.MeshBasicMaterial({ vertexColors: true }),
    );
    const pos = globe.geometry.attributes.position;
    const rgb = [];
    for (let i = 0; i < pos.count; i++) {
      const t = Math.min(2.99, 1.5 * (pos.getX(i) + 1));
      const j = Math.floor(t);
      const col = colors[j]
        .clone()
        .lerp(colors[j + 1], t - j)
        .lerp(new T.Color("#ffffff"), 0.24 + 0.6 * Math.abs(pos.getY(i)));
      rgb.push(col.r, col.g, col.b);
    }
    globe.geometry.setAttribute("color", new T.Float32BufferAttribute(rgb, 3));
    cylinder(0, -0.28, 0, 1, 0.43, 1.29, white);
    cylinder(0, -1.24, 0, 0.425, 0.38, 0.66, metal("#858f9a"));
    for (let i = 0; i < 5; i++)
      cylinder(0, -1.01 - i * 0.126, 0, 0.455, 0.432, 0.06, metal("#d3d5d7"));
    cylinder(0, -1.64, 0, 0.36, 0.19, 0.19, black);
    const bulb = globe.material as T.MeshBasicMaterial;
    return (amount: number) => bulb.color.setRGB(1, 1 - amount * 0.41, 1 - amount * 0.85);
  } else if (slug === "indoor-camera-2k") {
    cylinder(0, -1.42, 0, 0.85, 1.12, 0.32, white);
    cylinder(0, -1.23, 0, 0.81, 0.89, 0.08, black);
    cylinder(0, -1.09, 0, 0.8, 0.83, 0.22, white);
    const head = new T.Group();
    root.add(head);
    const { ball: headBall, cylinder: lens } = parts(head);
    headBall(0, 0.18, 0, 1.26, 1.35, 1.22, white);
    headBall(0, 0.22, 0.62, 0.94, 1.1, 0.69, black);
    for (const [r, z, col] of [
      [0.51, 1.26, metal("#415065")],
      [0.44, 1.32, black],
      [0.33, 1.39, metal("#113d6d")],
      [0.22, 1.44, glow("#061124")],
    ] as const)
      lens(0, 0.29, z, r, r, 0.095, col).rotation.x = Math.PI / 2;
    headBall(-0.088, 0.39, 1.495, 0.057, 0.057, 0.022, glow("#7dd8ff"));
    headBall(0, -0.49, 1.17, 0.037, 0.037, 0.04, blue);
    return (amount: number) => {
      head.rotation.y = -1.28 * amount;
    };
  } else {
    box(-0.55, 0, -0.11, 1.04, 3.74, 0.54, black, 0.21);
    box(-0.55, 0.04, 0.178, 0.97, 3.57, 0.08, metal("#273445"), 0.04);
    for (let i = 0; i < 12; i++)
      ball(
        -0.84 + (i % 3) * 0.29,
        1.18 - Math.floor(i / 3) * 0.28,
        0.229,
        0.046,
        0.047,
        0.02,
        blue,
      );
    cylinder(-0.55, -0.54, 0.44, 0.36, 0.36, 0.5, black).rotation.x = Math.PI / 2;
    const handle = new T.Group();
    handle.position.set(-0.55, -0.54, 0.72);
    root.add(handle);
    parts(handle).box(1.05, 0, 0, 2.68, 0.54, 0.38, black, 0.17);
    mesh(new T.TorusGeometry(0.152, 0.018, 12, 48), blue, -0.54, -0.54, 0.916);
    return (amount: number) => {
      handle.rotation.z = -0.56 * amount;
      blue.color.setRGB(0.04, 0.66 + 0.34 * amount, 1 - 0.64 * amount);
    };
  }
}
