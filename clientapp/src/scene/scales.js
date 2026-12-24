// Assay balance: the left pan holds what the banks report, the right pan what the marketplaces and couriers report. The beam leans to the heavier side.
// data: { left: [{ label, short, value, color }], right: [...] }
import { CapsuleGeometry, CylinderGeometry, Group, LatheGeometry, Mesh, MeshBasicMaterial, MeshPhysicalMaterial, MeshStandardMaterial, Quaternion, SphereGeometry, TorusGeometry, Vector2, Vector3, ConeGeometry } from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { clamp, noise, normalsOf, rnd } from './stage.js';
import { card, fit, scratched, wood } from './props.js';

const FONT = 'Newsreader Variable'; const ARM = 4.35; const TOP = 6.35; const SLOTS = [[-1.74, 0], [-0.59, 0.42], [0.59, 0.42], [1.74, 0]]; const DROP = 4.2;
const lathe = (pts, n = 64) => new LatheGeometry(pts.map((p) => new Vector2(...p)), n);

function chain(from, to) { // oval links, every second one turned by a quarter
  const a = new Vector3(...from); const b = new Vector3(...to); const len = a.distanceTo(b); const n = Math.round(len / 0.135); const q = new Quaternion().setFromUnitVectors(new Vector3(0, 1, 0), b.clone().sub(a).normalize()); const out = [];
  for (let i = 0; i < n; i++) { const g = new TorusGeometry(0.052, 0.015, 6, 12).scale(0.72, 1.5, 1); if (i % 2) g.rotateY(Math.PI / 2); g.applyQuaternion(q); const p = a.clone().lerp(b, (i + 0.5) / n); out.push(g.translate(p.x, p.y, p.z)); }
  return mergeGeometries(out);
}

export function build({ scene, key, redraw }) {
  key.color.set('#fff4e2'); key.intensity = 1.9; key.position.set(-6, 13, 9); scene.environmentIntensity = 0.55;
  const add = (geo, mat, parent = scene) => { const m = new Mesh(geo, mat); m.castShadow = m.receiveShadow = true; parent.add(m); return m; };
  const brass = new MeshStandardMaterial({ color: '#d9a548', map: scratched([3, 3]), metalness: 1, roughness: 0.2 }); const dull = new MeshStandardMaterial({ color: '#a87a32', map: scratched([2, 5]), metalness: 1, roughness: 0.42 });
  const steel = new MeshStandardMaterial({ color: '#dfe5e6', map: scratched([1, 4]), metalness: 1, roughness: 0.22 }); const ebony = new MeshStandardMaterial({ ...wood('#6b3f2a', '#24110b', [2, 0.6]), roughness: 0.32 });
  const lacquer = new MeshPhysicalMaterial({ color: '#04685c', roughness: 0.2, clearcoat: 1, clearcoatRoughness: 0.08 }); const felt = new MeshStandardMaterial({ color: '#0a4d45', roughness: 1, normalMap: normalsOf(noise(128, 40, 2), 128, 1.6, { repeat: [6, 3] }) });

  // plinth with a felt top, brass feet and a maker's plate
  add(new RoundedBoxGeometry(8.6, 0.55, 3.5, 5, 0.12).translate(0, 0.43, 0), ebony); add(new RoundedBoxGeometry(8.95, 0.16, 3.85, 3, 0.07).translate(0, 0.18, 0), ebony); add(new RoundedBoxGeometry(8.1, 0.05, 3.05, 2, 0.02).translate(0, 0.72, 0), felt);
  add(mergeGeometries([-1, 1].flatMap((x) => [-1, 1].map((z) => lathe([[0, 0], [0.24, 0], [0.3, 0.06], [0.2, 0.14], [0, 0.14]], 24).translate(x * 4, 0, z * 1.55)))), brass);
  // column: turned foot, fluted shaft, collar
  add(lathe([[0, 0.72], [1.02, 0.72], [1.02, 0.82], [0.88, 0.9], [0.7, 0.94], [0.54, 1.06], [0.42, 1.28], [0.4, 1.4], [0.5, 1.46], [0.5, 1.56], [0.32, 1.66], [0, 1.66]]), brass); const shaft = [];
  for (let i = 0; i < 14; i++) { const a = (i / 14) * Math.PI * 2; shaft.push(new CapsuleGeometry(0.062, 3.7, 4, 10).translate(Math.cos(a) * 0.235, 3.62, Math.sin(a) * 0.235)); } add(mergeGeometries(shaft), brass); add(new CylinderGeometry(0.22, 0.22, 4, 24).translate(0, 3.6, 0), dull);
  add(lathe([[0, 5.42], [0.42, 5.42], [0.48, 5.5], [0.38, 5.62], [0.3, 5.66], [0.3, 5.9], [0.46, 5.98], [0.46, 6.08], [0.2, 6.16], [0, 6.16]]), brass); add(new SphereGeometry(0.34, 32, 20).scale(1, 0.72, 1).translate(0, 3.55, 0), lacquer); add(new TorusGeometry(0.335, 0.045, 10, 40).rotateX(Math.PI / 2).translate(0, 3.55, 0), brass);
  // ivory dial behind the pointer
  const dial = card(2.5, 1.35, (g, w, h) => {
    const cy = -0.78; const mid = Math.PI / 2; g.beginPath(); g.arc(w / 2, cy, 2.05, mid - 0.56, mid + 0.56); g.arc(w / 2, cy, 1.5, mid + 0.56, mid - 0.56, true); g.closePath(); g.fillStyle = '#efe2c0'; g.fill(); g.strokeStyle = '#8a6426'; g.lineWidth = 0.035; g.stroke();
    for (let i = -10; i <= 10; i++) { const a = mid + i * 0.05; const big = i % 5 === 0; g.lineWidth = big ? 0.03 : 0.014; g.strokeStyle = i === 0 ? '#b0392b' : '#2a3a36'; const c = Math.cos(a); const s = Math.sin(a); g.beginPath(); g.moveTo(w / 2 + c * 1.98, cy + s * 1.98); g.lineTo(w / 2 + c * (big ? 1.68 : 1.82), cy + s * (big ? 1.68 : 1.82)); g.stroke(); }
  }, { px: 200, transparent: true, side: 2 }); dial.position.set(0, 5.02, 0.42); scene.add(dial); add(new CylinderGeometry(0.05, 0.05, 0.5, 12).rotateX(Math.PI / 2).translate(0, 5.45, 0.2), brass);

  // beam: tapered open truss with bosses, knife edges and hooks
  const beam = new Group(); beam.position.set(0, TOP, 0); scene.add(beam); const parts = [];
  const rod = (x1, y1, x2, y2, r) => { const l = Math.hypot(x2 - x1, y2 - y1); const g = new CylinderGeometry(r * 0.82, r, l, 14); g.rotateZ(Math.atan2(y2 - y1, x2 - x1) - Math.PI / 2); return g.translate((x1 + x2) / 2, (y1 + y2) / 2, 0); };
  for (const s of [-1, 1]) {
    parts.push(rod(0, 0.5, s * ARM, 0.05, 0.085), rod(0, -0.16, s * ARM, -0.03, 0.07)); for (let i = 1; i < 6; i++) { const x = (s * ARM * i) / 6; const t = 0.5 - 0.45 * (i / 6); const b = -0.16 + 0.13 * (i / 6); const x2 = (s * ARM * (i + 0.5)) / 6; parts.push(rod(x, b, x, t, 0.035), rod(x, b, x2, t - 0.04, 0.026)); }
    parts.push(new SphereGeometry(0.19, 24, 16).translate(s * ARM, 0, 0), new TorusGeometry(0.17, 0.05, 10, 26).translate(s * (ARM + 0.16), -0.02, 0), new ConeGeometry(0.09, 0.3, 16).rotateZ(-s * Math.PI / 2).translate(s * (ARM + 0.42), 0, 0));
  }
  add(mergeGeometries(parts), brass, beam); add(lathe([[0, -0.3], [0.44, -0.3], [0.5, -0.18], [0.5, 0.18], [0.44, 0.3], [0, 0.3]]).rotateX(Math.PI / 2).translate(0, 0.12, 0), brass, beam); add(new CylinderGeometry(0.3, 0.3, 0.66, 40).rotateX(Math.PI / 2).translate(0, 0.12, 0), lacquer, beam); add(new CylinderGeometry(0.09, 0.09, 0.74, 24).rotateX(Math.PI / 2).translate(0, 0.12, 0), steel, beam);
  add(lathe([[0, 0], [0.1, 0], [0.16, 0.14], [0.07, 0.24], [0.13, 0.4], [0.05, 0.6], [0, 0.72]], 28).translate(0, 0.56, 0), brass, beam); const needle = add(new ConeGeometry(0.055, 2.05, 12).rotateX(Math.PI).translate(0, -1.12, 0.52), new MeshStandardMaterial({ color: '#243d3a', metalness: 0.7, roughness: 0.3 }), beam); needle.castShadow = false; add(new CylinderGeometry(0.05, 0.05, 0.4, 12).rotateX(Math.PI / 2).translate(0, -0.12, 0.35), steel, beam);

  // pans on three chains each, with the weights standing on them
  const plate = lathe([[0, -0.34], [0.5, -0.33], [1.1, -0.25], [1.62, -0.08], [1.86, 0.06], [1.92, 0.12], [1.86, 0.13], [1.58, -0.02], [1.08, -0.18], [0, -0.26]], 80); const hot = [];
  const sides = [-1, 1].map((s) => {
    const hang = new Group(); scene.add(hang); const swing = new Group(); hang.add(swing); const hooks = [];
    for (let k = 0; k < 3; k++) { const a = [-1.571, 0.3, 2.84][k]; const p = [Math.cos(a) * 2.42, -DROP + 0.14, Math.sin(a) * 2.42 * (k ? 1 : 0.98)]; add(chain([0, -0.42, 0], p), brass, swing).receiveShadow = false; hooks.push(new SphereGeometry(0.075, 14, 10).translate(...p)); }
    add(mergeGeometries([...hooks, new TorusGeometry(0.12, 0.034, 8, 24).translate(0, -0.2, 0), new SphereGeometry(0.11, 16, 12).translate(0, -0.38, 0)]), brass, swing); const pan = add(plate, new MeshStandardMaterial({ color: '#e2b257', map: scratched([5, 2]), metalness: 1, roughness: 0.17, side: 2 }), swing); pan.position.y = -DROP; pan.scale.set(1.32, 1, 1.32);
    add(new CylinderGeometry(1.8, 1.8, 0.02, 60).translate(0, -DROP - 0.155, 0), new MeshStandardMaterial({ color: s < 0 ? '#115a80' : '#8a5320', roughness: 0.95 }), swing);
    const weights = SLOTS.map(([x, z]) => {
      const g = new Group(); g.position.set(x, -DROP - 0.14, z); swing.add(g); const body = new Group(); g.add(body); g.add(new Mesh(new CylinderGeometry(0.76, 0.76, 2.1, 10).translate(0, 0.9, 0), new MeshBasicMaterial({ visible: false }))); // steady target while the pan swings
      const enamel = new MeshPhysicalMaterial({ roughness: 0.24, metalness: 0.25, clearcoat: 1, clearcoatRoughness: 0.12 });
      add(lathe([[0, 0], [0.92, 0], [1, 0.08], [1, 0.34], [0.95, 0.42], [0.95, 1.42], [1, 1.5], [1, 1.72], [0.9, 1.84], [0.42, 1.96], [0.3, 2.06], [0.27, 2.2], [0.42, 2.36], [0.44, 2.52], [0.3, 2.68], [0, 2.72]], 48), enamel, body); add(mergeGeometries([0.08, 0.38, 1.46, 1.76].map((y) => new TorusGeometry(0.985, 0.03, 8, 48).rotateX(Math.PI / 2).translate(0, y, 0))), brass, body);
      const tag = card(0.86, 0.44, null, { px: 240, roughness: 0.6 }); g.add(tag); return { g, body, enamel, tag, size: 0.3, lift: 0 };
    });
    return { s, hang, swing, weights };
  });
  // little weights and tweezers left on the plinth
  const set = []; [[-2.9, 0.2], [-2.55, 0.16], [-2.28, 0.12], [2.6, 0.18], [2.95, 0.13]].forEach(([x, r]) => set.push(lathe([[0, 0], [r, 0], [r, r * 1.5], [r * 0.4, r * 1.7], [r * 0.45, r * 2.2], [0, r * 2.3]], 24).translate(x, 0.75, 1.05 + rnd() * 0.15))); add(mergeGeometries(set), dull);
  for (const s of [-1, 1]) { const t = add(new RoundedBoxGeometry(1.5, 0.025, 0.05, 2, 0.01), steel); t.position.set(3.05, 0.78, 0.55 + s * 0.05); t.rotation.set(0, 0.35 + s * 0.05, 0); }

  let tilt = 0; let speed = 0; let rest = 0; let push = 0; let lists = [[], []];
  const label = (w, it) => w.tag.redraw((g, cw, ch) => { g.fillStyle = '#e9dfc4'; g.fillRect(0, 0, cw, ch); g.strokeStyle = '#a87a32'; g.lineWidth = 0.02; g.strokeRect(0.03, 0.03, cw - 0.06, ch - 0.06); g.textAlign = 'center'; g.fillStyle = '#1e2f2c'; fit(g, it.label, cw / 2, 0.2, cw - 0.1, 0.17, 'Be Vietnam Pro', 700); g.fillStyle = '#0d1f1c'; fit(g, it.short, cw / 2, 0.37, cw - 0.1, 0.19, FONT, 700); });
  const relabel = () => { sides.forEach((p, i) => p.weights.forEach((w, k) => lists[i][k] && label(w, lists[i][k]))); redraw(); }; document.fonts?.load(`700 20px "${FONT}"`).then(relabel);
  return {
    eye: [0, 6.1, 17.6], look: [0, 3.85, 0], fov: 30, aspect: 1.75, sway: 1.5, hot,
    setData(d) {
      lists = [(d?.left || []).slice(0, 4), (d?.right || []).slice(0, 4)]; const max = Math.max(1, ...lists.flat().map((x) => x.value)); hot.length = 0; const sum = lists.map((l) => l.reduce((n, x) => n + x.value, 0)); let id = 0;
      sides.forEach((p, i) => p.weights.forEach((w, k) => {
        const it = lists[i][k]; w.g.visible = !!it; if (!it) return; w.g.userData.i = id++; hot.push(w.g); const spread = lists[i].length < 3 ? 0.62 : 1; w.g.position.x = lists[i].length === 1 ? 0 : SLOTS[k][0] * spread; w.g.position.z = lists[i].length === 1 ? 0 : SLOTS[k][1];
        w.size = 0.27 + 0.25 * Math.cbrt(it.value / max); w.body.scale.setScalar(w.size); w.enamel.color.set(it.color); w.tag.position.set(0, w.size * 0.9, w.size + 0.045); w.tag.scale.setScalar(1.24);
      }));
      rest = sum[0] + sum[1] ? clamp(((sum[0] - sum[1]) / Math.max(sum[0], sum[1])) * 0.34, -0.17, 0.17) : 0; push = 0; speed = 0.028; relabel();
    },
    update(t, dt, { open, mouse, live, ground }) {
      const f = Math.min(dt, 3); push -= f / 60; if (push < 0) { push = 9; speed += (rnd() - 0.5 > 0 ? 1 : -1) * 0.011; } // every few seconds someone breathes on the balance
      const hand = live ? clamp(ground.x / 9, -1, 1) * -0.028 : 0; speed += (rest + hand - tilt) * 0.0032 * f; speed *= Math.pow(open >= 0 ? 0.8 : 0.986, f); /* hold still under the pointer */ tilt = clamp(tilt + speed * f, -0.24, 0.24); beam.rotation.z = tilt;
      const c = Math.cos(tilt); const s = Math.sin(tilt); sides.forEach((p) => { const x = p.s * (ARM + 0.16); p.hang.position.set(x * c, TOP + x * s - 0.02, 0); p.swing.rotation.z = clamp(-speed * 4.5 * p.s, -0.12, 0.12) + Math.sin(t * 1.7 + p.s) * 0.006; p.swing.rotation.y = Math.sin(t * 0.35 + p.s) * 0.05 + mouse.x * 0.08; p.weights.forEach((w) => { if (!w.g.visible) return; w.lift += ((open === w.g.userData.i ? 1 : 0) - w.lift) * (1 - Math.pow(0.86, f)); w.body.position.y = w.lift * 0.32; w.tag.position.y = w.size * 0.9 + w.lift * 0.32; w.enamel.emissive.copy(w.enamel.color); w.enamel.emissiveIntensity = w.lift * 0.35; }); });
      redraw();
    },
  };
}
