// Axis Building Generator - Standalone 3D Viewport Engine
let scene, camera, renderer, controls;
let buildingGroup, gridHelper, shadowPlane, scaleFigureGroup;
let sunLight, fillLight, hemiLight;
let turntableActive = false;
let currentTimePreset = 'daylight';
let currentWallTint = '#ffffff';

// State
let currentRenderMode = 'shaded';
let weatherState = {
    snow: 0.0,
    rain: 0.0,
    wear: 0.2,
    emission: 0.65,
    parallax: 1.0
};

// Global Error Handler
window.onerror = function(msg, url, line) {
    const errText = `JS Error: ${msg} (Line ${line})`;
    console.error(errText);
    notifyHost({ type: 'error', message: errText });
};

function initViewport() {
    try {
        const container = document.getElementById('viewport-container');
        const canvas = document.getElementById('webgl-canvas');

        // Scene
        scene = new THREE.Scene();
        scene.background = new THREE.Color(0x131518);
        scene.fog = new THREE.FogExp2(0x131518, 0.007);

        // Camera
        camera = new THREE.PerspectiveCamera(45, window.innerWidth / window.innerHeight, 0.5, 1000);
        camera.position.set(45, 35, 55);

        // Renderer
        renderer = new THREE.WebGLRenderer({ canvas: canvas, antialias: true, powerPreference: "high-performance" });
        renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2.0));
        renderer.setSize(window.innerWidth, window.innerHeight);
        renderer.shadowMap.enabled = true;
        renderer.shadowMap.type = THREE.PCFSoftShadowMap;
        renderer.toneMapping = THREE.ACESFilmicToneMapping;
        renderer.toneMappingExposure = 1.15;

        // Controls
        controls = new THREE.OrbitControls(camera, renderer.domElement);
        controls.enableDamping = true;
        controls.dampingFactor = 0.05;
        controls.maxPolarAngle = Math.PI / 2 - 0.01;
        controls.minDistance = 5;
        controls.maxDistance = 350;
        controls.target.set(0, 15, 0);

        // Lighting
        setupLighting();

        // Environment Grid & Ground
        setupEnvironment();

        // Building Root Group
        buildingGroup = new THREE.Group();
        scene.add(buildingGroup);

        // Event Listeners
        window.addEventListener('resize', onWindowResize);
        setupUIControls();

        // IPC with Host Application
        setupHostCommunication();

        // Start Render Loop
        animate();

        // Signal Host that Viewport is ready
        notifyHost({ type: 'ready' });
    } catch (e) {
        console.error("Init Error:", e);
        notifyHost({ type: 'error', message: "Init Error: " + e.message });
    }
}

function setupLighting() {
    hemiLight = new THREE.HemisphereLight(0xeef4ff, 0x2e3540, 0.95);
    hemiLight.position.set(0, 100, 0);
    scene.add(hemiLight);

    // Primary Sun Light
    sunLight = new THREE.DirectionalLight(0xfff8ee, 1.35);
    sunLight.position.set(50, 80, 45);
    sunLight.castShadow = true;
    sunLight.shadow.mapSize.width = 2048;
    sunLight.shadow.mapSize.height = 2048;
    sunLight.shadow.camera.near = 10;
    sunLight.shadow.camera.far = 250;
    sunLight.shadow.camera.left = -60;
    sunLight.shadow.camera.right = 60;
    sunLight.shadow.camera.top = 60;
    sunLight.shadow.camera.bottom = -60;
    sunLight.shadow.bias = -0.0005;
    scene.add(sunLight);

        // Secondary Soft Fill Light (illuminates back faces and setbacks)
    fillLight = new THREE.DirectionalLight(0xaac0dd, 0.75);
    fillLight.position.set(-50, 60, -45);
    scene.add(fillLight);
}

function setupEnvironment() {
    gridHelper = new THREE.GridHelper(160, 80, 0x0098ff, 0x252a33);
    gridHelper.position.y = -0.225;
    scene.add(gridHelper);

    const groundGeo = new THREE.PlaneGeometry(350, 350);
    const groundMat = new THREE.ShadowMaterial({ opacity: 0.45 });
    shadowPlane = new THREE.Mesh(groundGeo, groundMat);
    shadowPlane.rotation.x = -Math.PI / 2;
    shadowPlane.position.y = -0.23;
    shadowPlane.receiveShadow = true;
    scene.add(shadowPlane);

    // 1.75m Human Scale Reference Group (placed outside main entrance edge)
    scaleFigureGroup = new THREE.Group();
    const figMat = new THREE.MeshStandardMaterial({ color: 0x00d0ff, roughness: 0.4, metalness: 0.1, emissive: 0x003344 });
    const body = new THREE.Mesh(new THREE.CylinderGeometry(0.18, 0.16, 1.35, 10), figMat);
    body.position.y = 0.75;
    const head = new THREE.Mesh(new THREE.SphereGeometry(0.14, 10, 10), figMat);
    head.position.y = 1.60;
    const baseRing = new THREE.Mesh(new THREE.CylinderGeometry(0.35, 0.35, 0.04, 16), figMat);
    baseRing.position.y = 0.02;
    scaleFigureGroup.add(body, head, baseRing);
    scaleFigureGroup.position.set(3.5, 0, -14);
    scaleFigureGroup.visible = false;
    scene.add(scaleFigureGroup);
}

function setupUIControls() {
    document.querySelectorAll('[data-mode]').forEach(btn => {
        btn.addEventListener('click', () => {
            document.querySelectorAll('[data-mode]').forEach(b => b.classList.remove('active'));
            btn.classList.add('active');
            setRenderMode(btn.dataset.mode);
        });
    });

    document.querySelectorAll('[data-cam]').forEach(btn => {
        btn.addEventListener('click', () => {
            snapCameraPreset(btn.dataset.cam);
        });
    });

    document.getElementById('btn-reset-cam').addEventListener('click', () => {
        focusCameraOnBuilding();
    });

    document.getElementById('btn-turntable').addEventListener('click', (e) => {
        turntableActive = !turntableActive;
        controls.autoRotate = turntableActive;
        controls.autoRotateSpeed = 1.4;
        e.currentTarget.classList.toggle('active', turntableActive);
    });

    document.getElementById('btn-toggle-grid').addEventListener('click', (e) => {
        gridHelper.visible = !gridHelper.visible;
        e.currentTarget.classList.toggle('active', gridHelper.visible);
    });

    document.getElementById('btn-toggle-scale').addEventListener('click', (e) => {
        if (scaleFigureGroup) {
            scaleFigureGroup.visible = !scaleFigureGroup.visible;
            e.currentTarget.classList.toggle('active', scaleFigureGroup.visible);
        }
    });

    document.getElementById('btn-snapshot').addEventListener('click', () => {
        takeViewportSnapshot();
    });
}

function snapCameraPreset(preset) {
    const box = new THREE.Box3().setFromObject(buildingGroup);
    const size = box.isEmpty() ? new THREE.Vector3(24, 28, 18) : box.getSize(new THREE.Vector3());
    const center = box.isEmpty() ? new THREE.Vector3(0, 14, 0) : box.getCenter(new THREE.Vector3());
    const maxDim = Math.max(size.x, size.y, size.z, 15);
    const fov = camera.fov * (Math.PI / 180);
    const dist = Math.abs(maxDim / 2 / Math.tan(fov / 2)) * 1.65;

    if (preset === 'front') {
        camera.position.set(center.x, center.y, center.z - dist);
    } else if (preset === 'side') {
        camera.position.set(center.x + dist, center.y, center.z);
    } else if (preset === 'top') {
        camera.position.set(center.x, center.y + dist * 1.15, center.z + 0.01);
    } else {
        camera.position.set(center.x + dist * 0.72, center.y + dist * 0.48, center.z + dist * 0.72);
    }
    controls.target.copy(center);
    controls.update();
}

function takeViewportSnapshot() {
    if (!renderer || !scene || !camera) return;
    renderer.render(scene, camera);
    const dataUrl = renderer.domElement.toDataURL('image/png');
    notifyHost({ type: 'screenshot', dataUrl: dataUrl });
}

function updateLightingEnvironment(preset, azimuthDeg, elevationDeg) {
    currentTimePreset = preset || currentTimePreset;
    const azRad = (azimuthDeg !== undefined ? azimuthDeg : 42) * (Math.PI / 180);
    const elRad = (elevationDeg !== undefined ? elevationDeg : 52) * (Math.PI / 180);
    const r = 110;
    sunLight.position.set(
        r * Math.cos(elRad) * Math.sin(azRad),
        Math.max(8, r * Math.sin(elRad)),
        r * Math.cos(elRad) * Math.cos(azRad)
    );

    if (currentTimePreset === 'golden') {
        scene.background.setHex(0x1f1924);
        scene.fog.color.setHex(0x1f1924);
        hemiLight.color.setHex(0xffd2a6);
        hemiLight.groundColor.setHex(0x2d2438);
        hemiLight.intensity = 0.85;
        sunLight.color.setHex(0xffa75e);
        sunLight.intensity = 1.65;
        fillLight.color.setHex(0x6e84b8);
        fillLight.intensity = 0.6;
        renderer.toneMappingExposure = 1.12;
    } else if (currentTimePreset === 'overcast') {
        scene.background.setHex(0x21262e);
        scene.fog.color.setHex(0x21262e);
        hemiLight.color.setHex(0xdce6f2);
        hemiLight.groundColor.setHex(0x3a404a);
        hemiLight.intensity = 1.25;
        sunLight.color.setHex(0xe8eef5);
        sunLight.intensity = 0.75;
        fillLight.color.setHex(0xc2cedd);
        fillLight.intensity = 0.95;
        renderer.toneMappingExposure = 1.08;
    } else if (currentTimePreset === 'night') {
        scene.background.setHex(0x090c14);
        scene.fog.color.setHex(0x090c14);
        hemiLight.color.setHex(0x283b66);
        hemiLight.groundColor.setHex(0x0f121a);
        hemiLight.intensity = 0.55;
        sunLight.color.setHex(0x7ca2e6);
        sunLight.intensity = 0.50;
        fillLight.color.setHex(0x1d2b48);
        fillLight.intensity = 0.45;
        renderer.toneMappingExposure = 1.35;
    } else {
        // Daylight studio
        scene.background.setHex(0x131518);
        scene.fog.color.setHex(0x131518);
        hemiLight.color.setHex(0xeef4ff);
        hemiLight.groundColor.setHex(0x2e3540);
        hemiLight.intensity = 0.95;
        sunLight.color.setHex(0xfff8ee);
        sunLight.intensity = 1.35;
        fillLight.color.setHex(0xaac0dd);
        fillLight.intensity = 0.75;
        renderer.toneMappingExposure = 1.15;
    }
}

function setRenderMode(mode) {
    currentRenderMode = mode;
    buildingGroup.traverse(child => {
        if (child.isMesh) {
            updateMeshMaterialForMode(child);
        }
    });
}

function updateMeshMaterialForMode(mesh) {
    if (!mesh.userData.originalMaterial) return;

    if (currentRenderMode === 'wireframe') {
        mesh.material = new THREE.MeshBasicMaterial({
            color: 0x00d0ff,
            wireframe: true
        });
    } else if (currentRenderMode === 'clay') {
        mesh.material = new THREE.MeshStandardMaterial({
            color: 0xe6e6e6,
            roughness: 0.9,
            metalness: 0.0,
            side: THREE.DoubleSide
        });
    } else if (currentRenderMode === 'normals') {
        mesh.material = new THREE.MeshNormalMaterial({ side: THREE.DoubleSide });
    } else {
        // Full Shaded PBR
        mesh.material = mesh.userData.originalMaterial;
    }
}

// Custom Shader Injection for Window Parallax & Weather Effects
function applyCustomShaders(mat, isWindow) {
    mat.onBeforeCompile = (shader) => {
        shader.uniforms.uSnow = { value: weatherState.snow };
        shader.uniforms.uRain = { value: weatherState.rain };
        shader.uniforms.uWear = { value: weatherState.wear };
        shader.uniforms.uEmissionFactor = { value: weatherState.emission };
        shader.uniforms.uParallaxEnabled = { value: weatherState.parallax };

        mat.userData.shader = shader;

        // Vertex Shader
        shader.vertexShader = shader.vertexShader.replace(
            '#include <common>',
            `#include <common>
             varying vec3 vWorldNormalCustom;
             varying vec3 vWorldPositionCustom;`
        );
        shader.vertexShader = shader.vertexShader.replace(
            '#include <worldpos_vertex>',
            `#include <worldpos_vertex>
             vWorldPositionCustom = (modelMatrix * vec4(transformed, 1.0)).xyz;
             vWorldNormalCustom = normalize((modelMatrix * vec4(normal, 0.0)).xyz);`
        );

        // Fragment Shader
        shader.fragmentShader = shader.fragmentShader.replace(
            '#include <common>',
            `#include <common>
             uniform float uSnow;
             uniform float uRain;
             uniform float uWear;
             uniform float uEmissionFactor;
             uniform float uParallaxEnabled;
             varying vec3 vWorldNormalCustom;
             varying vec3 vWorldPositionCustom;`
        );

        if (isWindow) {
            // Parallax room simulation
            shader.fragmentShader = shader.fragmentShader.replace(
                '#include <emissivemap_fragment>',
                `#include <emissivemap_fragment>
                 if (uParallaxEnabled > 0.5) {
                     vec3 viewDir = normalize(cameraPosition - vWorldPositionCustom);
                     vec2 roomGrid = fract(vWorldPositionCustom.xy * 0.5 + viewDir.xy * 0.15);
                     float isLit = step(0.35, sin(floor(vWorldPositionCustom.y * 0.3) * 17.0 + floor(vWorldPositionCustom.x * 0.3) * 11.0));
                     vec3 roomLight = vec3(1.0, 0.85, 0.6) * isLit * uEmissionFactor * 1.5;
                     totalEmissiveRadiance += roomLight * (1.0 - smoothstep(0.42, 0.5, abs(roomGrid.x - 0.5)));
                 }`
            );
        }

        // Weather, Edge Wear & Grunge Simulation
        shader.fragmentShader = shader.fragmentShader.replace(
            '#include <dithering_fragment>',
            `#include <dithering_fragment>
             // 1. Wear & Architectural Grunge
             if (uWear > 0.005) {
                 float groundGrime = clamp((2.5 - vWorldPositionCustom.y) * 0.45, 0.0, 1.0);
                 float streaks = clamp(sin(vWorldPositionCustom.x * 3.2) * cos(vWorldPositionCustom.z * 3.2), 0.0, 1.0) * 0.35;
                 float noiseEdge = (sin(vWorldPositionCustom.x * 1.5 + vWorldPositionCustom.y * 1.8) * 0.5 + 0.5) *
                                   (cos(vWorldPositionCustom.z * 1.5 + vWorldPositionCustom.y * 1.2) * 0.5 + 0.5);
                 
                 float grungeMask = clamp((groundGrime * 0.65 + streaks * 0.25 + noiseEdge * 0.25) * uWear, 0.0, 0.65);
                 vec3 darkGrime = vec3(0.38, 0.34, 0.30);
                 gl_FragColor.rgb = mix(gl_FragColor.rgb, gl_FragColor.rgb * darkGrime * 1.8, grungeMask);

                 float luma = dot(gl_FragColor.rgb, vec3(0.299, 0.587, 0.114));
                 gl_FragColor.rgb = mix(gl_FragColor.rgb, vec3(luma), uWear * 0.18);

                 // Biological Reclamation (Moss & Lichen) on upward and exposed surfaces
                 if (uWear > 0.45) {
                     float upward = clamp(vWorldNormalCustom.y, 0.0, 1.0);
                     float mossNoise = (sin(vWorldPositionCustom.x * 2.8 + vWorldPositionCustom.z * 1.9) * 0.5 + 0.5) *
                                       (cos(vWorldPositionCustom.y * 1.5 + vWorldPositionCustom.z * 2.1) * 0.5 + 0.5);
                     float mossMask = upward * smoothstep(0.38, 0.82, mossNoise) * ((uWear - 0.45) / 0.55);
                     vec3 mossColor = vec3(0.22, 0.35, 0.12);
                     gl_FragColor.rgb = mix(gl_FragColor.rgb, mossColor, mossMask * 0.75);
                 }
             }

             // 2. Snow Accumulation
             if (uSnow > 0.01) {
                 float snowMask = clamp((vWorldNormalCustom.y - 0.35) * 3.5, 0.0, 1.0) * uSnow;
                 gl_FragColor.rgb = mix(gl_FragColor.rgb, vec3(0.92, 0.95, 0.98), snowMask * 0.92);
             }

             // 3. Rain & Surface Wetness
             if (uRain > 0.01) {
                 gl_FragColor.rgb = mix(gl_FragColor.rgb, gl_FragColor.rgb * 0.55, uRain * 0.6);
             }`
        );
    };
}

// Texture System & PBR Material Pipeline
const textureLoader = new THREE.TextureLoader();
const textureCache = new Map();
let currentTexKey = 'concrete';
let currentTexRes = '1k';

// Custom Uploaded PBR Maps State
let customPbrMaps = {
    diffuse: null,
    normal: null,
    roughness: null,
    active: false
};

function handleSetCustomTexture(data) {
    if (data.diffuse) {
        customPbrMaps.diffuse = textureLoader.load(data.diffuse, (tex) => {
            tex.wrapS = THREE.RepeatWrapping;
            tex.wrapT = THREE.RepeatWrapping;
            tex.generateMipmaps = true;
            tex.needsUpdate = true;
            if (renderer && scene && camera) renderer.render(scene, camera);
        });
    }
    if (data.normal) {
        customPbrMaps.normal = textureLoader.load(data.normal, (tex) => {
            tex.wrapS = THREE.RepeatWrapping;
            tex.wrapT = THREE.RepeatWrapping;
            tex.generateMipmaps = true;
            tex.needsUpdate = true;
            if (renderer && scene && camera) renderer.render(scene, camera);
        });
    } else {
        customPbrMaps.normal = null;
    }
    if (data.roughness) {
        customPbrMaps.roughness = textureLoader.load(data.roughness, (tex) => {
            tex.wrapS = THREE.RepeatWrapping;
            tex.wrapT = THREE.RepeatWrapping;
            tex.generateMipmaps = true;
            tex.needsUpdate = true;
            if (renderer && scene && camera) renderer.render(scene, camera);
        });
    } else {
        customPbrMaps.roughness = null;
    }
    customPbrMaps.active = true;
    currentTexKey = 'custom';
    updateBuildingTextures();
}

function getPbrTexture(filename) {
    if (!textureCache.has(filename)) {
        const tex = textureLoader.load(
            'textures/' + filename,
            (t) => {
                t.wrapS = THREE.RepeatWrapping;
                t.wrapT = THREE.RepeatWrapping;
                t.generateMipmaps = true;
                t.minFilter = THREE.LinearMipmapLinearFilter;
                t.magFilter = THREE.LinearFilter;
                t.needsUpdate = true;
                if (renderer && scene && camera) {
                    renderer.render(scene, camera);
                }
            },
            undefined,
            (err) => {
                console.warn("Texture not loaded:", filename);
            }
        );
        tex.wrapS = THREE.RepeatWrapping;
        tex.wrapT = THREE.RepeatWrapping;
        textureCache.set(filename, tex);
    }
    return textureCache.get(filename);
}

// Receive and Build Mesh from Host
function loadMeshFromJson(jsonInput, texKey, texRes) {
    try {
        if (texKey) currentTexKey = texKey;
        if (texRes) currentTexRes = texRes;

        const data = (typeof jsonInput === 'string') ? JSON.parse(jsonInput) : jsonInput;
        if (!data || !data.vertices || !data.submeshes) {
            console.warn("Invalid mesh data received:", data);
            return;
        }

        // Clear previous geometry
        while (buildingGroup.children.length > 0) {
            const obj = buildingGroup.children[0];
            buildingGroup.remove(obj);
            if (obj.geometry) obj.geometry.dispose();
        }

        const verts = new Float32Array(data.vertices);
        const norms = new Float32Array(data.normals);
        const uvs = new Float32Array(data.uvs);

        let minY = Infinity, maxY = -Infinity;

        // Build Submeshes
        data.submeshes.forEach(sub => {
            if (!sub.indices || sub.indices.length === 0) return;

            const geo = new THREE.BufferGeometry();
            geo.setAttribute('position', new THREE.BufferAttribute(verts, 3));
            geo.setAttribute('normal', new THREE.BufferAttribute(norms, 3));
            geo.setAttribute('uv', new THREE.BufferAttribute(uvs, 2));
            geo.setIndex(sub.indices);

            // Compute bounds so Three.js doesn't cull
            geo.computeBoundingBox();
            geo.computeBoundingSphere();

            const isWin = sub.isWindow === true;
            let col = new THREE.Color(sub.color[0], sub.color[1], sub.color[2]);
            const emissiveCol = sub.emission ? new THREE.Color(sub.emission[0], sub.emission[1], sub.emission[2]) : new THREE.Color(0, 0, 0);

            const mat = new THREE.MeshStandardMaterial({
                color: col,
                roughness: Math.max(0.04, sub.roughness * (1.0 - weatherState.rain * 0.8)),
                metalness: sub.metallic,
                emissive: emissiveCol,
                emissiveIntensity: isWin ? weatherState.emission : 1.0,
                side: THREE.DoubleSide
            });

            // Bind Real PBR Maps
            if (sub.material === 'Wall_PBR') {
                const tintCol = new THREE.Color(currentWallTint || '#ffffff');
                if (currentTexKey === 'custom' && customPbrMaps.active && customPbrMaps.diffuse) {
                    mat.map = customPbrMaps.diffuse;
                    if (customPbrMaps.normal) {
                        mat.normalMap = customPbrMaps.normal;
                        mat.normalScale = new THREE.Vector2(1.0, 1.0);
                    }
                    if (customPbrMaps.roughness) {
                        mat.roughnessMap = customPbrMaps.roughness;
                    }
                    mat.color = tintCol;
                } else {
                    mat.map = getPbrTexture(`${currentTexKey}_diff_${currentTexRes}.jpg`);
                    mat.normalMap = getPbrTexture(`${currentTexKey}_nor_${currentTexRes}.jpg`);
                    mat.normalScale = new THREE.Vector2(1.0, 1.0);
                    mat.roughnessMap = getPbrTexture(`${currentTexKey}_rough_${currentTexRes}.jpg`);
                    mat.color = tintCol;
                }
            } else if (sub.material === 'Roof_Stone') {
                mat.map = getPbrTexture(`roof_diff_${currentTexRes}.jpg`);
                mat.normalMap = getPbrTexture(`roof_nor_${currentTexRes}.jpg`);
                mat.normalScale = new THREE.Vector2(0.8, 0.8);
                mat.roughnessMap = getPbrTexture(`roof_rough_${currentTexRes}.jpg`);
                mat.color = new THREE.Color(0.9, 0.9, 0.9);
            } else if (sub.material === 'Ground_Plinth' || sub.material === 'Sidewalk_Paving') {
                mat.map = getPbrTexture(`concrete_diff_${currentTexRes}.jpg`);
                mat.normalMap = getPbrTexture(`concrete_nor_${currentTexRes}.jpg`);
                mat.roughnessMap = getPbrTexture(`concrete_rough_${currentTexRes}.jpg`);
                mat.color = (sub.material === 'Sidewalk_Paving') ? new THREE.Color(0.65, 0.67, 0.70) : new THREE.Color(0.85, 0.85, 0.85);
            } else if (sub.material === 'Wall_Trim') {
                mat.normalMap = getPbrTexture(`plaster_nor_${currentTexRes}.jpg`);
                mat.normalScale = new THREE.Vector2(0.4, 0.4);
            } else if (sub.material === 'Wood_Plank') {
                mat.map = getPbrTexture(`wood_diff_${currentTexRes}.jpg`);
                mat.normalMap = getPbrTexture(`wood_nor_${currentTexRes}.jpg`);
                mat.roughnessMap = getPbrTexture(`wood_rough_${currentTexRes}.jpg`);
                mat.color = new THREE.Color(0.70, 0.55, 0.42);
            } else if (sub.material === 'Concrete_Rubble') {
                mat.map = getPbrTexture(`concrete_diff_${currentTexRes}.jpg`);
                mat.normalMap = getPbrTexture(`concrete_nor_${currentTexRes}.jpg`);
                mat.roughnessMap = getPbrTexture(`concrete_rough_${currentTexRes}.jpg`);
                mat.color = new THREE.Color(0.62, 0.60, 0.56);
            } else if (sub.material === 'Foliage_Ivy') {
                mat.color = new THREE.Color(0.22, 0.40, 0.14);
                mat.roughness = 0.85;
                mat.metalness = 0.05;
            } else if (sub.material === 'Rusted_Steel') {
                mat.color = new THREE.Color(0.46, 0.28, 0.18);
                mat.roughness = 0.72;
                mat.metalness = 0.55;
            }

            applyCustomShaders(mat, isWin);

            const mesh = new THREE.Mesh(geo, mat);
            mesh.castShadow = true;
            mesh.receiveShadow = true;
            mesh.frustumCulled = false;
            mesh.userData.originalMaterial = mat;
            mesh.userData.materialName = sub.material;
            mesh.userData.isWindow = isWin;

            updateMeshMaterialForMode(mesh);
            buildingGroup.add(mesh);
        });

        // Calculate Y bounds
        for (let i = 1; i < verts.length; i += 3) {
            const y = verts[i];
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
        }

        const buildingHeight = (maxY !== -Infinity && minY !== Infinity) ? (maxY - minY) : 25;
        controls.target.set(0, buildingHeight * 0.45, 0);
        controls.update();

        // Dynamically scale shadow frustum & position scale reference figure cleanly
        const bBox = new THREE.Box3().setFromObject(buildingGroup);
        if (!bBox.isEmpty()) {
            const bSize = bBox.getSize(new THREE.Vector3());
            const bCenter = bBox.getCenter(new THREE.Vector3());
            const shadowHalf = Math.max(60, Math.max(bSize.x, bSize.y, bSize.z) * 0.95);
            sunLight.shadow.camera.left = -shadowHalf;
            sunLight.shadow.camera.right = shadowHalf;
            sunLight.shadow.camera.top = shadowHalf;
            sunLight.shadow.camera.bottom = -shadowHalf;
            sunLight.shadow.camera.far = Math.max(250, shadowHalf * 4.5);
            sunLight.shadow.camera.updateProjectionMatrix();

            if (scaleFigureGroup) {
                scaleFigureGroup.position.set(bCenter.x + bSize.x * 0.15, 0, bBox.min.z - 1.2);
            }
        }

        // Auto-frame camera so new building geometry is always centered and visible
        focusCameraOnBuilding();

        notifyHost({ type: 'meshLoaded', totalMeshes: buildingGroup.children.length });
    } catch (e) {
        console.error("loadMeshFromJson Error:", e);
        notifyHost({ type: 'error', message: "Mesh Load Error: " + e.message });
    }
}

function updateBuildingTextures() {
    buildingGroup.traverse(child => {
        if (child.isMesh && child.userData.materialName) {
            const matName = child.userData.materialName;
            const mat = child.userData.originalMaterial;
            if (!mat) return;

            if (matName === 'Wall_PBR') {
                const tintCol = currentWallTint || '#ffffff';
                if (currentTexKey === 'custom' && customPbrMaps.active && customPbrMaps.diffuse) {
                    mat.map = customPbrMaps.diffuse;
                    mat.normalMap = customPbrMaps.normal || null;
                    mat.roughnessMap = customPbrMaps.roughness || null;
                    mat.color.set(tintCol);
                    mat.needsUpdate = true;
                } else {
                    mat.map = getPbrTexture(`${currentTexKey}_diff_${currentTexRes}.jpg`);
                    mat.normalMap = getPbrTexture(`${currentTexKey}_nor_${currentTexRes}.jpg`);
                    mat.roughnessMap = getPbrTexture(`${currentTexKey}_rough_${currentTexRes}.jpg`);
                    mat.color.set(tintCol);
                    mat.needsUpdate = true;
                }
            } else if (matName === 'Roof_Stone') {
                mat.map = getPbrTexture(`roof_diff_${currentTexRes}.jpg`);
                mat.normalMap = getPbrTexture(`roof_nor_${currentTexRes}.jpg`);
                mat.roughnessMap = getPbrTexture(`roof_rough_${currentTexRes}.jpg`);
                mat.needsUpdate = true;
            } else if (matName === 'Ground_Plinth' || matName === 'Sidewalk_Paving') {
                mat.map = getPbrTexture(`concrete_diff_${currentTexRes}.jpg`);
                mat.normalMap = getPbrTexture(`concrete_nor_${currentTexRes}.jpg`);
                mat.roughnessMap = getPbrTexture(`concrete_rough_${currentTexRes}.jpg`);
                mat.needsUpdate = true;
            } else if (matName === 'Wood_Plank') {
                mat.map = getPbrTexture(`wood_diff_${currentTexRes}.jpg`);
                mat.normalMap = getPbrTexture(`wood_nor_${currentTexRes}.jpg`);
                mat.roughnessMap = getPbrTexture(`wood_rough_${currentTexRes}.jpg`);
                mat.needsUpdate = true;
            } else if (matName === 'Concrete_Rubble') {
                mat.map = getPbrTexture(`concrete_diff_${currentTexRes}.jpg`);
                mat.normalMap = getPbrTexture(`concrete_nor_${currentTexRes}.jpg`);
                mat.roughnessMap = getPbrTexture(`concrete_rough_${currentTexRes}.jpg`);
                mat.needsUpdate = true;
            }
        }
    });
    if (renderer && scene && camera) renderer.render(scene, camera);
}

function updateWeatherUniforms(snow, rain, wear, emission, parallax) {
    weatherState.snow = snow;
    weatherState.rain = rain;
    weatherState.wear = wear;
    weatherState.emission = emission;
    if (parallax !== undefined) weatherState.parallax = parallax ? 1.0 : 0.0;

    buildingGroup.traverse(child => {
        if (child.isMesh && child.userData.originalMaterial) {
            const mat = child.userData.originalMaterial;
            if (mat.userData && mat.userData.shader) {
                const s = mat.userData.shader;
                s.uniforms.uSnow.value = snow;
                s.uniforms.uRain.value = rain;
                s.uniforms.uWear.value = wear;
                s.uniforms.uEmissionFactor.value = emission;
                if (s.uniforms.uParallaxEnabled) s.uniforms.uParallaxEnabled.value = weatherState.parallax;
            }
            if (child.userData.isWindow) {
                mat.emissiveIntensity = emission;
            }
            mat.roughness = Math.max(0.04, (child.userData.isWindow ? 0.05 : 0.6) * (1.0 - rain * 0.85));
            mat.needsUpdate = true;
        }
    });
}

function focusCameraOnBuilding() {
    if (!buildingGroup || buildingGroup.children.length === 0) return;

    const box = new THREE.Box3().setFromObject(buildingGroup);
    if (box.isEmpty()) return;

    const size = box.getSize(new THREE.Vector3());
    const center = box.getCenter(new THREE.Vector3());

    const maxDim = Math.max(size.x, size.y, size.z, 15);
    const fov = camera.fov * (Math.PI / 180);
    let cameraDistance = Math.abs(maxDim / 2 / Math.tan(fov / 2)) * 1.55;

    camera.position.set(center.x + cameraDistance * 0.72, center.y + cameraDistance * 0.48, center.z + cameraDistance * 0.72);
    camera.lookAt(center);
    controls.target.copy(center);
    controls.update();
}

function onWindowResize() {
    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
    renderer.setSize(window.innerWidth, window.innerHeight);
}

function animate() {
    requestAnimationFrame(animate);
    controls.update();
    renderer.render(scene, camera);
}

// IPC Handlers
function setupHostCommunication() {
    if (window.chrome && window.chrome.webview) {
        window.chrome.webview.addEventListener('message', (event) => {
            const msg = event.data;
            if (!msg) return;

            if (msg.type === 'loadMesh') {
                if (msg.wallTint) currentWallTint = msg.wallTint;
                if (msg.customDiffuse) {
                    customPbrMaps.diffuse = textureLoader.load(msg.customDiffuse, (tex) => {
                        tex.wrapS = THREE.RepeatWrapping;
                        tex.wrapT = THREE.RepeatWrapping;
                        tex.generateMipmaps = true;
                        tex.needsUpdate = true;
                        if (renderer && scene && camera) renderer.render(scene, camera);
                    });
                    if (msg.customNormal) {
                        customPbrMaps.normal = textureLoader.load(msg.customNormal, (tex) => {
                            tex.wrapS = THREE.RepeatWrapping;
                            tex.wrapT = THREE.RepeatWrapping;
                            tex.generateMipmaps = true;
                            tex.needsUpdate = true;
                            if (renderer && scene && camera) renderer.render(scene, camera);
                        });
                    }
                    if (msg.customRoughness) {
                        customPbrMaps.roughness = textureLoader.load(msg.customRoughness, (tex) => {
                            tex.wrapS = THREE.RepeatWrapping;
                            tex.wrapT = THREE.RepeatWrapping;
                            tex.generateMipmaps = true;
                            tex.needsUpdate = true;
                            if (renderer && scene && camera) renderer.render(scene, camera);
                        });
                    }
                    customPbrMaps.active = true;
                }
                loadMeshFromJson(msg.data, msg.textureKey, msg.textureQuality);
            } else if (msg.type === 'setCustomTexture') {
                handleSetCustomTexture(msg);
            } else if (msg.type === 'updateTexture') {
                if (msg.textureKey) currentTexKey = msg.textureKey;
                if (msg.textureQuality) currentTexRes = msg.textureQuality;
                updateBuildingTextures();
            } else if (msg.type === 'updateWeather') {
                updateWeatherUniforms(msg.snow, msg.rain, msg.wear, msg.emission, msg.parallax);
            } else if (msg.type === 'updateLighting') {
                updateLightingEnvironment(msg.preset, msg.azimuth, msg.elevation);
            } else if (msg.type === 'resetCamera') {
                focusCameraOnBuilding();
            } else if (msg.type === 'setRenderMode') {
                setRenderMode(msg.mode);
            }
        });
    }
}

function notifyHost(data) {
    if (window.chrome && window.chrome.webview) {
        window.chrome.webview.postMessage(data);
    }
}

if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', initViewport);
} else {
    initViewport();
}
