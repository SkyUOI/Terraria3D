import { useEffect, useRef, useState } from "react";
import * as THREE from "three";
import { OrbitControls } from "three/examples/jsm/controls/OrbitControls.js";
import { GLTFLoader } from "three/examples/jsm/loaders/GLTFLoader.js";
import { useI18n } from "../i18n";

export interface CraftExhibit {
  id: number;
  zh: string;
  en: string;
  subZh: string;
  subEn: string;
  accent: string;
}

export const CRAFT_EXHIBITS: CraftExhibit[] = [
  {
    id: 4876,
    zh: "森林晶塔",
    en: "Forest Pylon",
    subZh: "手工 Blender 3D 建模 · 悬浮水晶与雕花石座",
    subEn: "Handcrafted Blender 3D · Floating crystal & carved pedestal",
    accent: "#52d17c",
  },
  {
    id: 4916,
    zh: "神圣晶塔",
    en: "Hallow Pylon",
    subZh: "圣地紫晶配色 · 像素级边缘锐度保留",
    subEn: "Hallowed crystal palette · Crisp pixel-edge fidelity",
    accent: "#d896ff",
  },
  {
    id: 3885,
    zh: "金宝箱",
    en: "Golden Chest",
    subZh: "海盗入侵战利品 · 原版正面像素画融合 3D 包边",
    subEn: "Pirate Invasion loot · Vanilla pixel front with gilded trim",
    accent: "#f2c14e",
  },
  {
    id: 33,
    zh: "熔炉",
    en: "Furnace",
    subZh: "经典制作站 · 立体石拱结构与暖光炉膛",
    subEn: "Classic crafting station · Layered stonework & warm hearth",
    accent: "#f59e56",
  },
  {
    id: 178,
    zh: "红玉",
    en: "Ruby",
    subZh: "体素掉落物管线 · 2×2 像素精度 3D 切面重构",
    subEn: "Voxel drop pipeline · Reconstructed from 2×2 pixel silhouette",
    accent: "#f45d75",
  },
];

export function Hero3DShowcase({
  activeIdx,
}: {
  activeIdx: number;
}) {
  const { locale } = useI18n();
  const isZh = locale === "zh";
  const [loading, setLoading] = useState(true);
  const mountRef = useRef<HTMLDivElement | null>(null);
  const active = CRAFT_EXHIBITS[activeIdx] || CRAFT_EXHIBITS[0];

  useEffect(() => {
    const container = mountRef.current;
    if (!container) return;
    setLoading(true);

    const width = container.clientWidth || 560;
    const height = container.clientHeight || 460;

    const scene = new THREE.Scene();
    const camera = new THREE.PerspectiveCamera(30, width / height, 0.05, 100);
    camera.position.set(2.25, 1.15, 3.05);

    const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
    renderer.setSize(width, height, false);
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    renderer.setClearColor(0x000000, 0);
    container.innerHTML = "";
    container.appendChild(renderer.domElement);

    const controls = new OrbitControls(camera, renderer.domElement);
    controls.target.set(0, 0.02, 0);
    controls.enableDamping = true;
    controls.dampingFactor = 0.06;
    controls.enablePan = false;
    controls.minDistance = 2.0;
    controls.maxDistance = 5.6;
    controls.autoRotate = true;
    controls.autoRotateSpeed = 1.35;

    // Gallery studio lighting: soft key + subtle warm fill + accent rim
    scene.add(new THREE.AmbientLight(0xe2e8f0, 0.92));
    const key = new THREE.DirectionalLight(0xfffaf0, 1.55);
    key.position.set(3.2, 5.2, 4.2);
    scene.add(key);

    const fill = new THREE.DirectionalLight(0x93c5fd, 0.45);
    fill.position.set(-4, 1, 2);
    scene.add(fill);

    const rim = new THREE.DirectionalLight(new THREE.Color(active.accent), 0.85);
    rim.position.set(-2.5, 2.2, -3.5);
    scene.add(rim);

    // Ultra-minimalist hairline floor ring
    const ringGeo = new THREE.RingGeometry(0.76, 0.775, 72);
    const ringMat = new THREE.MeshBasicMaterial({
      color: 0xffffff,
      side: THREE.DoubleSide,
      transparent: true,
      opacity: 0.14,
    });
    const ring = new THREE.Mesh(ringGeo, ringMat);
    ring.rotation.x = -Math.PI / 2;
    ring.position.y = -0.72;
    scene.add(ring);

    const loader = new GLTFLoader();
    let disposed = false;
    let modelGroup: THREE.Object3D | null = null;

    loader.load(
      `/api/assets/model-glb/${active.id}`,
      (gltf) => {
        if (disposed) return;
        const obj = gltf.scene;
        obj.traverse((child) => {
          if (child instanceof THREE.Mesh) {
            const mats = Array.isArray(child.material) ? child.material : [child.material];
            for (const m of mats) {
              if (m && "map" in m && m.map instanceof THREE.Texture) {
                m.map.magFilter = THREE.NearestFilter;
                m.map.minFilter = THREE.NearestFilter;
                m.map.needsUpdate = true;
              }
            }
          }
        });

        const box = new THREE.Box3().setFromObject(obj);
        const size = box.getSize(new THREE.Vector3());
        const center = box.getCenter(new THREE.Vector3());
        const sphere = box.getBoundingSphere(new THREE.Sphere());
        const radius = sphere.radius || 0.5;
        const scale = 0.72 / radius;
        obj.scale.setScalar(scale);
        obj.position.set(-center.x * scale, -center.y * scale + 0.14, -center.z * scale);
        ring.position.y = -(size.y * scale) / 2 + 0.04;

        const pivot = new THREE.Group();
        pivot.add(obj);
        scene.add(pivot);
        modelGroup = pivot;
        setLoading(false);
      },
      undefined,
      () => {
        if (!disposed) setLoading(false);
      }
    );

    let raf = 0;
    const clock = new THREE.Clock();
    const animate = () => {
      raf = requestAnimationFrame(animate);
      const t = clock.getElapsedTime();
      if (modelGroup) {
        modelGroup.position.y = Math.sin(t * 1.4) * 0.04;
      }
      controls.update();
      renderer.render(scene, camera);
    };
    animate();

    const onResize = () => {
      const w = container.clientWidth || 560;
      const h = container.clientHeight || 560;
      camera.aspect = w / h;
      camera.updateProjectionMatrix();
      renderer.setSize(w, h, false);
    };
    const resizeObserver = new ResizeObserver(onResize);
    resizeObserver.observe(container);
    window.addEventListener("resize", onResize);

    return () => {
      disposed = true;
      cancelAnimationFrame(raf);
      resizeObserver.disconnect();
      window.removeEventListener("resize", onResize);
      controls.dispose();
      renderer.dispose();
    };
  }, [active.id, active.accent]);

  return (
    <div
      className="gallery-stage"
      style={{ ["--exhibit-accent" as string]: active.accent }}
    >
      <div className="gallery-spotlight" />
      <div className="gallery-canvas" ref={mountRef} />
      {loading && (
        <div className="gallery-loading">{isZh ? "载入 3D 展品..." : "Loading 3D exhibit..."}</div>
      )}

      <div className="gallery-meta-pill">
        <img
          src={`/api/assets/item-icon/${active.id}`}
          alt=""
          className="gallery-meta-sprite"
        />
        <div className="gallery-meta-text">
          <span className="gallery-meta-kicker">
            {isZh ? "原版 2D → 3D 实景" : "Vanilla 2D → 3D"}
          </span>
          <strong>{isZh ? active.zh : active.en}</strong>
        </div>
        <span className="gallery-drag-hint">
          {isZh ? "拖拽 360° 旋转" : "Drag to orbit"}
        </span>
      </div>
    </div>
  );
}
