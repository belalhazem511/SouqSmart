import * as T from "three";
import { RoundedBoxGeometry } from "three/addons/geometries/RoundedBoxGeometry.js";

// Each model owns its geometry and materials. All dimensions use the same local coordinates.
export function parts(parent: T.Group) {
  const materials = new Map<string, T.Material>();
  function material(value: string | T.Material) {
    if (typeof value !== "string") return value;
    if (!materials.has(value))
      materials.set(value, new T.MeshStandardMaterial({ color: value, roughness: 0.48 }));
    return materials.get(value)!;
  }
  function mesh(
    geometry: T.BufferGeometry,
    color: string | T.Material,
    x: number,
    y: number,
    z: number,
  ) {
    const obj = new T.Mesh(geometry, material(color));
    obj.position.set(x, y, z);
    parent.add(obj);
    return obj;
  }
  function box(
    x: number,
    y: number,
    z: number,
    w: number,
    h: number,
    d: number,
    color: string | T.Material,
    r = 0,
  ) {
    return mesh(
      r ? new RoundedBoxGeometry(w, h, d, 3, r) : new T.BoxGeometry(w, h, d),
      color,
      x,
      y,
      z,
    );
  }
  function ball(
    x: number,
    y: number,
    z: number,
    w: number,
    h: number,
    d: number,
    color: string | T.Material,
  ) {
    const obj = mesh(new T.SphereGeometry(1, 32, 24), color, x, y, z);
    obj.scale.set(w, h, d);
    return obj;
  }
  function cylinder(
    x: number,
    y: number,
    z: number,
    top: number,
    bottom: number,
    length: number,
    color: string | T.Material,
  ) {
    return mesh(new T.CylinderGeometry(top, bottom, length, 48), color, x, y, z);
  }
  return { box, ball, cylinder, mesh };
}
export function glow(color: string) {
  return new T.MeshBasicMaterial({ color });
}
export function metal(color: string) {
  return new T.MeshStandardMaterial({ color, roughness: 0.24, metalness: 0.46 });
}
