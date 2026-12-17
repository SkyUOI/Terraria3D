import { useEffect, useRef, useState } from "react";
import * as THREE from "three";
import { OrbitControls } from "three/examples/jsm/controls/OrbitControls.js";
import { GLTFLoader } from "three/examples/jsm/loaders/GLTFLoader.js";
import { useI18n } from "../i18n";

interface Props {
  glbUrl: string;
  sourceLabel?: string;
}

export function ModelViewer3D({ glbUrl, sourceLabel }: Props) {
  const { locale } = useI18n();
  const mountRef = useRef<HTMLDivElement | null>(null);
  const cameraRef = useRef<THREE.PerspectiveCamera | null>(null);
  const controlsRef = useRef<OrbitControls | null>(null);
  const rootRef = useRef<THREE.Object3D | null>(null);
  const [wireframe, setWireframe] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    const container = mountRef.current;
    if (!container) return;

    setLoading(true);
    setError("");

    const width = container.clientWidth || 320;
    const height = container.clientHeight || 220;

    const scene = new THREE.Scene();
    scene.background = new THREE.Color("#111620");

    const camera = new THREE.PerspectiveCamera(38, width / height, 0.05, 100);
    camera.position.set(1.6, 1.1, 2.2);
    cameraRef.current = camera;

    const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: false });
    renderer.setSize(width, height);
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    container.innerHTML = "";
    container.appendChild(renderer.domElement);

    const controls = new OrbitControls(camera, renderer.domElement);
    controls.enableDamping = true;
    controls.dampingFactor = 0.08;
    controls.autoRotate = true;
    controls.autoRotateSpeed = 1.6;
    controlsRef.current = controls;

    // Terraria-friendly crisp lighting
    scene.add(new THREE.AmbientLight(0xffffff, 1.05));
    const keyLight = new THREE.DirectionalLight(0xffffff, 1.35);
    keyLight.position.set(3, 5, 4);
    scene.add(keyLight);
    const fillLight = new THREE.DirectionalLight(0x9ec5ff, 0.55);
    fillLight.position.set(-4, -2, -3);
    scene.add(fillLight);

    const grid = new THREE.GridHelper(3, 12, 0x2c374b, 0x1d2534);
    grid.position.y = -0.6;
    scene.add(grid);

    const loader = new GLTFLoader();
    let disposed = false;

    loader.load(
      glbUrl,
      (gltf) => {
        if (disposed) return;
        const obj = gltf.scene;
        // Preserve crisp voxel/pixel textures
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

        // Normalize scale & center at origin
        const box = new THREE.Box3().setFromObject(obj);
        const size = box.getSize(new THREE.Vector3());
        const center = box.getCenter(new THREE.Vector3());
        const maxDim = Math.max(size.x, size.y, size.z) || 1;
        const scale = 1.35 / maxDim;
        obj.scale.setScalar(scale);
        obj.position.set(-center.x * scale, -center.y * scale, -center.z * scale);
        grid.position.y = -(size.y * scale) / 2 - 0.05;

        scene.add(obj);
        rootRef.current = obj;
        setLoading(false);
      },
      undefined,
      () => {
        if (!disposed) {
          setError(locale === "zh" ? "3D 模型加载失败" : "Failed to load 3D model");
          setLoading(false);
        }
      }
    );

    let rafId = 0;
    const animate = () => {
      rafId = requestAnimationFrame(animate);
      controls.update();
      renderer.render(scene, camera);
    };
    animate();

    const onResize = () => {
      const w = container.clientWidth || 320;
      const h = container.clientHeight || 220;
      camera.aspect = w / h;
      camera.updateProjectionMatrix();
      renderer.setSize(w, h);
    };
    window.addEventListener("resize", onResize);

    return () => {
      disposed = true;
      cancelAnimationFrame(rafId);
      window.removeEventListener("resize", onResize);
      controls.dispose();
      renderer.dispose();
    };
  }, [glbUrl, locale]);

  useEffect(() => {
    const root = rootRef.current;
    if (!root) return;
    root.traverse((child) => {
      if (child instanceof THREE.Mesh) {
        const mats = Array.isArray(child.material) ? child.material : [child.material];
        for (const m of mats) {
          if (m && "wireframe" in m) {
            m.wireframe = wireframe;
          }
        }
      }
    });
  }, [wireframe]);

  const setView = (pos: [number, number, number]) => {
    const cam = cameraRef.current;
    const ctrl = controlsRef.current;
    if (!cam || !ctrl) return;
    ctrl.autoRotate = false;
    cam.position.set(pos[0], pos[1], pos[2]);
    ctrl.target.set(0, 0, 0);
    ctrl.update();
  };

  return (
    <div className="viewer-card">
      <div className="viewer-canvas" ref={mountRef} />
      {loading && <div className="viewer-overlay muted">Loading 3D...</div>}
      {error && <div className="viewer-overlay" style={{ color: "var(--danger)" }}>{error}</div>}
      <div className="viewer-toolbar">
        <button className="btn btn-sm btn-ghost" onClick={() => setView([0, 0.2, 2.3])}>
          {locale === "zh" ? "正面" : "Front"}
        </button>
        <button className="btn btn-sm btn-ghost" onClick={() => setView([2.3, 0.2, 0])}>
          {locale === "zh" ? "侧面" : "Side"}
        </button>
        <button className="btn btn-sm btn-ghost" onClick={() => setView([0, 0.2, -2.3])}>
          {locale === "zh" ? "背面" : "Back"}
        </button>
        <button
          className={`btn btn-sm ${wireframe ? "btn-primary" : "btn-ghost"}`}
          onClick={() => setWireframe((w) => !w)}
        >
          {locale === "zh" ? "线框" : "Wire"}
        </button>
        {sourceLabel && <span className="muted" style={{ marginLeft: "auto" }}>{sourceLabel}</span>}
      </div>
    </div>
  );
}
