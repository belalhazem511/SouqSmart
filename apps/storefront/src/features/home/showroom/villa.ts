import * as T from "three";
import { parts, glow } from "./geometry";

export function buildVilla(root: T.Group) {
  const { box, ball, cylinder, mesh } = parts(root);
  const white = "#e1edff",
    frame = "#233447",
    wood = "#b97a50",
    dark = "#112539";
  const led = glow("#ffe1a5"),
    pool = glow("#11addb"),
    edge = glow("#6ddfff");
  const windowGlass = new T.MeshStandardMaterial({
    color: "#18334b",
    emissive: "#ffa656",
    emissiveIntensity: 0.6,
  });
  const glass = new T.MeshPhysicalMaterial({
    color: "#a3e4ff",
    transparent: true,
    opacity: 0.18,
    roughness: 0.12,
    depthWrite: false,
  });
  const plaster = new T.MeshStandardMaterial({
    color: "#bfaf9f",
    emissive: "#ffb064",
    emissiveIntensity: 0.42,
  });
  const curtain = new T.MeshStandardMaterial({ color: "#efe0cb", side: T.DoubleSide });
  // Floating plinth, stone terrace and illuminated water.
  box(0, -0.33, 0.35, 10.6, 0.55, 7.1, dark, 0.19);
  box(0, -0.1, 0.35, 10.58, 0.055, 7.08, edge, 0.025);
  box(0, 0.01, 0.35, 10.64, 0.19, 7.12, "#98a8bc", 0.085);
  box(1.68, 0.13, 2.61, 6.2, 0.09, 2.19, white, 0.04);
  box(1.68, 0.181, 2.61, 5.95, 0.04, 1.96, pool);
  for (let i = 0; i < 23; i++) {
    const stripe = box(
      -1 + ((i * 1.385) % 5.35),
      0.208,
      1.8 + ((i * 1.21) % 1.57),
      0.14 + (i % 5) * 0.09,
      0.007,
      0.02,
      edge,
    );
    stripe.rotation.y = Math.sin(i) * 0.11;
  }
  for (let i = 0; i < 4; i++) box(-2.55, 0.16, 1.68 + i * 0.59, 1.65, 0.12, 0.47, white, 0.035);
  for (const side of [-1, 1]) box(side * 4.74, 0.14, -0.13, 0.83, 0.12, 5.55, "#32645e", 0.05);
  // Two offset volumes with deep eaves and floor-to-ceiling glazing.
  for (let level = 0; level < 2; level++) {
    const y = 0.22 + level * 2.48;
    const x = level ? -0.41 : 0;
    box(x, y, -0.66, level ? 8.2 : 8.8, 0.24, 4.25, white, 0.045);
    box(x, y + 1.22, -2.5, 7.75, 2.33, 0.16, plaster);
    box(x - 3.84, y + 1.22, -0.62, 0.17, 2.35, 3.85, white);
    box(x + 3.83, y + 1.22, -0.62, 0.15, 2.35, 3.85, white);
    box(x - 1.47, y + 1.22, -0.67, 0.13, 2.35, 3.7, plaster);
    box(x + 1.08, y + 2.28, 1.17, 5.45, 0.047, 0.07, led);
    box(x + 0.95, y + 1.23, 1.12, 5.37, 2.22, 0.025, glass);
    for (let j = 0; j < 5; j++) box(x - 1.45 + j * 1.3, y + 1.21, 1.15, 0.052, 2.35, 0.065, frame);
    box(x + 1.08, y + 0.14, 1.18, 5.32, 0.064, 0.08, frame);
    for (let j = 0; j < 3; j++) {
      const xx = x - 0.76 + j * 1.72;
      cylinder(xx, y + 2.05, 0.02, 0.015, 0.015, 0.55, frame);
      cylinder(xx, y + 1.78, 0.02, 0.1, 0.21, 0.21, "#bf8444");
      ball(xx, y + 1.67, 0.02, 0.13, 0.065, 0.13, led);
    }
    // Window frames along the sides and rear keep the house detailed from every angle.
    for (const side of [-1, 1]) {
      const wall = x + side * 3.94;
      for (const z of [-1.6, -0.74, 0.12]) {
        box(wall, y + 1.25, z, 0.045, 1.67, 0.75, frame);
        box(wall + 0.03 * side, y + 1.25, z, 0.025, 1.52, 0.61, windowGlass);
      }
      box(wall, y + 2.13, -0.74, 0.22, 0.09, 2.66, white);
    }
    for (let j = 0; j < 5; j++) {
      box(x - 2.84 + j * 1.41, y + 1.24, -2.62, 1.21, 1.7, 0.1, frame);
      box(x - 2.84 + j * 1.41, y + 1.24, -2.69, 1.09, 1.55, 0.05, windowGlass);
    }
    const lamp = new T.PointLight("#ffae54", 16, 7, 2);
    lamp.position.set(x + 0.9, y + 1.98, -0.72);
    root.add(lamp);
  }
  // Entry with pivoting door, recessed timber cladding and a numeric lock.
  box(-2.69, 1.44, 0.92, 2.35, 2.3, 0.09, frame);
  for (let i = 0; i < 17; i++) box(-3.82 + i * 0.142, 1.44, 1, 0.099, 2.3, 0.12, wood);
  box(-2.61, 1.37, 1.08, 1.38, 2.15, 0.11, dark);
  const hallway = glow("#ffbe74");
  box(-2.61, 1.37, 1.145, 1.24, 2.03, 0.01, hallway);
  const door = new T.Group();
  root.add(door);
  door.position.set(-3.24, 1.37, 1.16);
  parts(door).box(0.63, 0, 0, 1.26, 2.05, 0.09, "#6b4739");
  parts(door).box(1.07, 0.01, 0.077, 0.077, 0.79, 0.1, frame);
  parts(door).box(1.07, 0.32, 0.14, 0.047, 0.05, 0.02, edge);
  box(-3.58, 1.75, 1.15, 0.08, 0.63, 0.065, led);
  // Timber screen upstairs, roof edging and transparent balcony.
  box(-3.12, 3.94, 1, 2.38, 2.29, 0.11, frame);
  for (let i = 0; i < 17; i++) box(-4.25 + i * 0.14, 3.94, 1.12, 0.074, 2.28, 0.14, wood);
  box(-0.41, 5.18, -0.65, 8.43, 0.32, 4.42, white, 0.05);
  box(-0.41, 5.36, -0.66, 8.1, 0.065, 4, "#6885a0");
  for (let i = 0; i < 3; i++) {
    box(-0.41, 5.42, -1.85 + i * 1.2, 7.9, 0.095, 0.045, "#8da1b5");
  }
  // Skylight with a recessed frame.
  box(-1.15, 5.45, -0.62, 3.38, 0.18, 1.87, frame, 0.04);
  for (let i = 0; i < 3; i++) box(-2.23 + i * 1.08, 5.55, -0.62, 1.02, 0.05, 1.73, "#38638a");
  box(0.87, 2.72, 1.68, 5.3, 0.17, 1.12, white, 0.035);
  box(0.87, 3.19, 2.15, 5.29, 0.79, 0.034, glass);
  box(0.87, 3.6, 2.15, 5.36, 0.043, 0.06, frame);
  for (let i = 0; i < 4; i++) box(-1.76 + i * 1.76, 3.19, 2.15, 0.03, 0.84, 0.04, frame);
  // Folded curtains slide across the upper floor.
  const curtains = [-1, 1].map((side) => {
    const panel = new T.Group();
    root.add(panel);
    panel.position.set(0.72 + side * 2.54, 3.94, 1.02);
    const fabric = new T.PlaneGeometry(1, 2.12, 80, 1);
    const points = fabric.attributes.position;
    for (let i = 0; i < points.count; i++)
      points.setZ(i, 0.047 * Math.cos(points.getX(i) * Math.PI * 20));
    fabric.computeVertexNormals();
    const cloth = new T.Mesh(fabric, curtain);
    cloth.position.x = -side * 0.5;
    panel.add(cloth);
    return panel;
  });
  // Living room and upper bedroom.
  box(0.72, 0.49, -0.93, 3.6, 0.42, 1.15, "#e9ddc4", 0.12);
  box(0.72, 0.84, -1.39, 3.6, 0.81, 0.28, "#e9ddc4", 0.12);
  for (let i = 0; i < 3; i++) box(-0.45 + i * 1.16, 0.72, -0.85, 1.12, 0.18, 0.81, "#fff4df", 0.08);
  for (const x of [-0.61, 1.95])
    box(x, 0.98, -1, 0.52, 0.49, 0.19, "#407382", 0.08).rotation.z = 0.14;
  cylinder(0.81, 0.54, 0.33, 0.61, 0.61, 0.09, wood);
  cylinder(0.81, 0.41, 0.33, 0.22, 0.32, 0.24, frame);
  box(0.28, 3.12, -0.87, 2.5, 0.51, 2.27, "#eee6de", 0.14);
  box(0.28, 3.04, -2.03, 2.65, 1.32, 0.19, wood, 0.06);
  box(0.28, 3.39, -0.29, 2.5, 0.12, 0.65, "#5a8e9d", 0.055);
  for (const x of [-0.33, 0.89]) box(x, 3.46, -1.55, 1.09, 0.19, 0.59, white, 0.085);
  // Faceted cypress and clipped shrubs on either side of the villa.
  function tree(x: number, z: number, h: number) {
    cylinder(x, 0.6, z, 0.044, 0.082, 1, "#675443");
    for (let i = 0; i < 3; i++) {
      const crown = mesh(
        new T.DodecahedronGeometry(0.53 - i * 0.05, 1),
        ["#195252", "#19716a", "#429580"][i],
        x,
        h * (0.43 + i * 0.18),
        z,
      );
      crown.scale.y = h * 0.64;
    }
  }
  tree(-4.73, 0.49, 3.85);
  tree(-4.56, 1.82, 2.65);
  tree(4.55, -1.04, 3.24);
  tree(4.72, 0.64, 2.05);
  for (let i = 0; i < 9; i++)
    ball(
      -4.94 + (i % 3) * 0.39,
      0.38,
      2.84 + Math.floor(i / 3) * 0.32,
      0.34,
      0.35,
      0.33,
      i % 2 ? "#26796f" : "#399280",
    );
  const lights = root.children.filter(
    (child): child is T.PointLight => child instanceof T.PointLight,
  );
  const cool = new T.Color("#5e8dae"),
    warm = new T.Color("#ffe1a5");
  return (state: { light: number; curtains: number; entry: number }) => {
    lights.forEach((l) => {
      l.intensity = state.light * 14;
    });
    windowGlass.emissiveIntensity = state.light * 0.69;
    hallway.color.lerpColors(cool, warm, state.light);
    led.color.lerpColors(cool, warm, state.light);
    plaster.emissiveIntensity = state.light * 0.42;
    curtains.forEach((panel) => {
      panel.scale.x = 0.26 + 2.28 * state.curtains;
    });
    door.rotation.y = -state.entry * 1.42;
  };
}
