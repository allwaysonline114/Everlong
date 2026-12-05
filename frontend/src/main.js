import * as THREE from 'three';

const PRIMARY_BLUE = 0x3d63ff;
const SOFT_BLUE = 0x6b88ff;
const ICE_BLUE = 0x9bb2ff;

function initPointerSpotlight(root) {
  if (!root) return;
  const selector = '.connection-card, .network-card, .maintenance-card, .advanced-card, .step';
  let activeCard = null;
  let rafId = 0;
  let pendingX = 0;
  let pendingY = 0;

  const commit = () => {
    rafId = 0;
    if (!activeCard) return;
    const rect = activeCard.getBoundingClientRect();
    if (!rect.width || !rect.height) return;
    const x = ((pendingX - rect.left) / rect.width) * 100;
    const y = ((pendingY - rect.top) / rect.height) * 100;
    activeCard.style.setProperty('--mx', `${x.toFixed(1)}%`);
    activeCard.style.setProperty('--my', `${y.toFixed(1)}%`);
  };

  root.addEventListener('pointermove', (event) => {
    const card = event.target?.closest?.(selector);
    if (!card) {
      if (activeCard) {
        activeCard.style.removeProperty('--mx');
        activeCard.style.removeProperty('--my');
        activeCard = null;
      }
      return;
    }
    if (activeCard && activeCard !== card) {
      activeCard.style.removeProperty('--mx');
      activeCard.style.removeProperty('--my');
    }
    activeCard = card;
    pendingX = event.clientX;
    pendingY = event.clientY;
    if (!rafId) rafId = requestAnimationFrame(commit);
  }, { passive: true });

  root.addEventListener('pointerleave', () => {
    if (activeCard) {
      activeCard.style.removeProperty('--mx');
      activeCard.style.removeProperty('--my');
      activeCard = null;
    }
  }, { passive: true });
}

function initThreeScene(host) {
  if (!host || document.getElementById('everlong-3d-canvas')) return;

  const canvas = document.createElement('canvas');
  canvas.id = 'everlong-3d-canvas';
  canvas.setAttribute('aria-hidden', 'true');
  host.prepend(canvas);

  let renderer;
  try {
    renderer = new THREE.WebGLRenderer({
      canvas,
      alpha: true,
      antialias: true,
      powerPreference: 'high-performance',
    });
  } catch {
    canvas.remove();
    return;
  }

  renderer.setClearColor(0x000000, 0);
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));

  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(42, 1, 0.1, 100);
  camera.position.set(0, 0, 12.5);

  const coreGroup = new THREE.Group();
  coreGroup.position.set(2.4, -0.4, -1.6);
  scene.add(coreGroup);

  // Outer geometric shield wireframe
  const outerGeo = new THREE.IcosahedronGeometry(2.35, 1);
  const outerEdges = new THREE.EdgesGeometry(outerGeo);
  const outerMat = new THREE.LineBasicMaterial({
    color: PRIMARY_BLUE,
    transparent: true,
    opacity: 0.22,
  });
  const outerMesh = new THREE.LineSegments(outerEdges, outerMat);
  coreGroup.add(outerMesh);

  // Inner counter-rotating octahedron core
  const innerGeo = new THREE.OctahedronGeometry(1.35, 0);
  const innerEdges = new THREE.EdgesGeometry(innerGeo);
  const innerMat = new THREE.LineBasicMaterial({
    color: SOFT_BLUE,
    transparent: true,
    opacity: 0.34,
  });
  const innerMesh = new THREE.LineSegments(innerEdges, innerMat);
  coreGroup.add(innerMesh);

  // Two tilted orbital telemetry rings
  const ring1Geo = new THREE.TorusGeometry(3.25, 0.014, 8, 96);
  const ring1Mat = new THREE.MeshBasicMaterial({
    color: PRIMARY_BLUE,
    transparent: true,
    opacity: 0.2,
  });
  const ring1 = new THREE.Mesh(ring1Geo, ring1Mat);
  ring1.rotation.set(Math.PI * 0.36, Math.PI * 0.12, 0);
  coreGroup.add(ring1);

  const ring2Geo = new THREE.TorusGeometry(3.85, 0.01, 8, 108);
  const ring2Mat = new THREE.MeshBasicMaterial({
    color: ICE_BLUE,
    transparent: true,
    opacity: 0.28,
  });
  const ring2 = new THREE.Mesh(ring2Geo, ring2Mat);
  ring2.rotation.set(-Math.PI * 0.28, Math.PI * 0.22, Math.PI * 0.15);
  coreGroup.add(ring2);

  // Floating 3D constellation particles + dynamic proximity links
  const particleCount = 72;
  const bounds = { x: 8.6, y: 5.4, z: 3.6 };
  const positions = new Float32Array(particleCount * 3);
  const velocities = new Float32Array(particleCount * 3);

  for (let i = 0; i < particleCount; i++) {
    const i3 = i * 3;
    positions[i3] = (Math.random() - 0.5) * bounds.x * 2;
    positions[i3 + 1] = (Math.random() - 0.5) * bounds.y * 2;
    positions[i3 + 2] = (Math.random() - 0.5) * bounds.z * 2 - 1.2;
    velocities[i3] = (Math.random() - 0.5) * 0.008;
    velocities[i3 + 1] = (Math.random() - 0.5) * 0.007;
    velocities[i3 + 2] = (Math.random() - 0.5) * 0.005;
  }

  const particleGeo = new THREE.BufferGeometry();
  particleGeo.setAttribute('position', new THREE.BufferAttribute(positions, 3));
  const particleMat = new THREE.PointsMaterial({
    color: PRIMARY_BLUE,
    size: 0.09,
    transparent: true,
    opacity: 0.45,
    sizeAttenuation: true,
  });
  const particles = new THREE.Points(particleGeo, particleMat);
  scene.add(particles);

  const maxLines = (particleCount * (particleCount - 1)) / 2;
  const linePositions = new Float32Array(maxLines * 6);
  const lineGeo = new THREE.BufferGeometry();
  lineGeo.setAttribute('position', new THREE.BufferAttribute(linePositions, 3));
  lineGeo.setDrawRange(0, 0);
  const lineMat = new THREE.LineBasicMaterial({
    color: SOFT_BLUE,
    transparent: true,
    opacity: 0.14,
  });
  const lineSegments = new THREE.LineSegments(lineGeo, lineMat);
  scene.add(lineSegments);

  let width = 1;
  let height = 1;
  const resize = () => {
    const rect = host.getBoundingClientRect();
    width = Math.max(1, Math.floor(rect.width));
    height = Math.max(1, Math.floor(rect.height));
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    renderer.setSize(width, height, false);
    camera.aspect = width / height;
    camera.updateProjectionMatrix();
    coreGroup.position.x = width >= 620 ? 2.5 : 0.8;
    coreGroup.scale.setScalar(width >= 620 ? 1 : 0.78);
  };

  resize();
  const resizeObserver = new ResizeObserver(resize);
  resizeObserver.observe(host);

  let pointerX = 0;
  let pointerY = 0;
  window.addEventListener('pointermove', (event) => {
    pointerX = (event.clientX / Math.max(1, window.innerWidth) - 0.5) * 2;
    pointerY = (event.clientY / Math.max(1, window.innerHeight) - 0.5) * 2;
  }, { passive: true });

  let energyBoost = 1;
  const detectState = () => {
    const connecting = Boolean(document.querySelector('#connection-progress:not([hidden])'));
    const deploying = Boolean(document.querySelector('.step.running'));
    const wide = host.classList.contains('wide');
    energyBoost = connecting || deploying ? 2.35 : wide ? 1.15 : 0.9;
  };
  detectState();

  const observer = new MutationObserver(detectState);
  observer.observe(host, {
    attributes: true,
    subtree: true,
    attributeFilter: ['class', 'hidden'],
  });

  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  let rafId = 0;

  const updateParticles = (speed) => {
    for (let i = 0; i < particleCount; i++) {
      const i3 = i * 3;
      positions[i3] += velocities[i3] * speed;
      positions[i3 + 1] += velocities[i3 + 1] * speed;
      positions[i3 + 2] += velocities[i3 + 2] * speed;

      if (positions[i3] > bounds.x || positions[i3] < -bounds.x) velocities[i3] *= -1;
      if (positions[i3 + 1] > bounds.y || positions[i3 + 1] < -bounds.y) velocities[i3 + 1] *= -1;
      if (positions[i3 + 2] > bounds.z - 1.2 || positions[i3 + 2] < -bounds.z - 1.2) velocities[i3 + 2] *= -1;
    }
    particleGeo.attributes.position.needsUpdate = true;

    let ptr = 0;
    const thresholdSq = 2.65 * 2.65;
    for (let i = 0; i < particleCount; i++) {
      const ax = positions[i * 3];
      const ay = positions[i * 3 + 1];
      const az = positions[i * 3 + 2];
      for (let j = i + 1; j < particleCount; j++) {
        const bx = positions[j * 3];
        const by = positions[j * 3 + 1];
        const bz = positions[j * 3 + 2];
        const dx = ax - bx;
        const dy = ay - by;
        const dz = az - bz;
        if (dx * dx + dy * dy + dz * dz < thresholdSq) {
          linePositions[ptr++] = ax;
          linePositions[ptr++] = ay;
          linePositions[ptr++] = az;
          linePositions[ptr++] = bx;
          linePositions[ptr++] = by;
          linePositions[ptr++] = bz;
        }
      }
    }
    lineGeo.setDrawRange(0, ptr / 3);
    lineGeo.attributes.position.needsUpdate = true;
  };

  let lastTime = performance.now();
  const renderFrame = (now) => {
    const dt = Math.min(0.05, (now - lastTime) / 1000);
    lastTime = now;
    const rate = dt * 60 * energyBoost;

    outerMesh.rotation.y += 0.0022 * rate;
    outerMesh.rotation.x += 0.0011 * rate;
    innerMesh.rotation.y -= 0.0034 * rate;
    innerMesh.rotation.z += 0.0018 * rate;
    ring1.rotation.z += 0.0024 * rate;
    ring2.rotation.z -= 0.0016 * rate;

    outerMat.opacity = energyBoost > 1.5 ? 0.34 : 0.22;
    innerMat.opacity = energyBoost > 1.5 ? 0.48 : 0.32;
    lineMat.opacity = energyBoost > 1.5 ? 0.22 : 0.14;

    camera.position.x += (pointerX * 0.45 - camera.position.x) * 0.04;
    camera.position.y += (-pointerY * 0.35 - camera.position.y) * 0.04;
    camera.lookAt(0, 0, -1);

    updateParticles(rate);
    renderer.render(scene, camera);
  };

  const loop = (now) => {
    if (document.hidden || reducedMotion.matches) {
      rafId = 0;
      return;
    }
    renderFrame(now);
    rafId = requestAnimationFrame(loop);
  };

  const startLoop = () => {
    if (reducedMotion.matches) {
      updateParticles(0);
      renderer.render(scene, camera);
      return;
    }
    if (!document.hidden && !rafId) {
      lastTime = performance.now();
      rafId = requestAnimationFrame(loop);
    }
  };

  document.addEventListener('visibilitychange', () => {
    if (!document.hidden) startLoop();
  });
  reducedMotion.addEventListener('change', () => {
    if (reducedMotion.matches && rafId) {
      cancelAnimationFrame(rafId);
      rafId = 0;
    }
    startLoop();
  });

  startLoop();
}

function bootstrap() {
  const host = document.getElementById('window');
  if (!host) return;
  initPointerSpotlight(host);
  initThreeScene(host);
}

if (document.readyState === 'loading') {
  document.addEventListener('DOMContentLoaded', bootstrap, { once: true });
} else {
  bootstrap();
}
