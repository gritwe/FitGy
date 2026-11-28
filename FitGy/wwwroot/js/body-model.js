import { api, el } from './fitgy-api.js';

const $ = id => document.getElementById(id);
const region = $('group');
const list = $('muscle-list');
const viewport = $('model');
const status = $('model-status');
const retry = $('retry-model');
const exercisesLink = $('all-exercises');
const cameraButtons = [...document.querySelectorAll('.body-toolbar button')];
let parts = new Map();
let selected;
let request = 0;
let viewer;
let catalogFallback = false;

const normalize = value => value.toLocaleLowerCase('ru').replaceAll('ё', 'е');

function setText(node, value) {
    node.textContent = value;
    node.hidden = !value;
}

function updateListSelection() {
    list.querySelectorAll('[data-object]').forEach(button => {
        button.setAttribute('aria-pressed', String(button.dataset.object === selected?.objectName));
    });
}

function renderList() {
    const search = normalize($('search').value.trim());
    const filtered = [...parts.values()].filter(part => (!region.value || region.value === part.group) &&
        (!search || normalize(part.nameRu + ' ' + part.nameLatin).includes(search)));
    list.replaceChildren(...filtered.map(part => {
        const item = el('li');
        const button = el('button', part.nameRu, 'muscle-item');
        button.type = 'button';
        button.dataset.object = part.objectName;
        button.addEventListener('click', () => choose(part, true));
        item.append(button);
        return item;
    }));
    updateListSelection();
    const hint = catalogFallback ? 'Связи с упражнениями проверяются при выборе. ' : '';
    $('catalog-status').textContent = hint + (filtered.length ? 'Объектов: ' + filtered.length : 'По этому запросу ничего не найдено.');
}

function groupLabel(part) {
    return [...region.options].find(option => option.value === part.group)?.textContent || '';
}

function clearSelection() {
    request++;
    selected = null;
    updateListSelection();
    viewer?.highlight(null);
    $('muscle-title').textContent = 'Выберите мышцу';
    $('muscle-description').textContent = 'Нажмите на объект модели или найдите его по названию.';
    $('clear-selection').hidden = true;
    setText($('bd-group-name'), '');
    setText($('muscle-latin'), '');
    setText($('mapping-note'), '');
    exercisesLink.hidden = true;
    exercisesLink.removeAttribute('href');
}

async function choose(part, fromList = false) {
    selected = part;
    const version = ++request;
    const title = $('muscle-title');
    title.textContent = part.nameRu;
    $('clear-selection').hidden = false;
    $('muscle-description').textContent = part.description || 'Описание пока не добавлено.';
    setText($('muscle-latin'), part.nameLatin);
    setText($('bd-group-name'), groupLabel(part));
    setText($('mapping-note'), 'Проверяем связь с упражнениями…');
    exercisesLink.hidden = true;
    exercisesLink.removeAttribute('href');
    updateListSelection();
    viewer?.highlight(part.objectName, fromList);
    if (fromList) title.focus();

    try {
        const data = await api('/api/muscle-model/objects/' + encodeURIComponent(part.objectName));
        if (version !== request) return;
        if (!data.muscle) {
            setText($('mapping-note'), 'Для этого объекта пока нет связи со справочником упражнений.');
            return;
        }
        setText($('bd-group-name'), data.muscle.muscleGroupName || groupLabel(part));
        if (!part.description && data.muscle.description) $('muscle-description').textContent = data.muscle.description;
        if (!data.exercises.length) {
            setText($('mapping-note'), 'Для этой мышцы пока нет упражнений.');
            return;
        }
        const params = new URLSearchParams({ muscleId: data.muscle.id });
        exercisesLink.href = '/html/exercises.html?' + params;
        exercisesLink.textContent = 'Упражнения · ' + data.exercises.length;
        exercisesLink.hidden = false;
        setText($('mapping-note'), '');
    } catch (error) {
        if (version === request) setText($('mapping-note'), 'Не удалось загрузить упражнения. Выберите мышцу ещё раз.');
    }
}

async function loadCatalog() {
    try {
        let entries;
        try {
            entries = await api('/api/muscle-model/catalog');
        } catch {
            entries = await api('/data/muscle-model.json');
            catalogFallback = true;
        }
        parts = new Map(entries.map(part => [part.objectName, part]));
        renderList();
    } catch {
        $('catalog-status').textContent = 'Не удалось загрузить справочник.';
    }
}

function setViewerState(message, ready = false, canRetry = false) {
    status.textContent = message;
    status.hidden = ready;
    retry.hidden = !canRetry;
    cameraButtons.forEach(button => { button.disabled = !ready; });
}

async function loadViewer() {
    let THREE, GLTFLoader, OrbitControls;
    try {
        [THREE, { GLTFLoader }, { OrbitControls }] = await Promise.all([
            import('three'),
            import('three/addons/loaders/GLTFLoader.js'),
            import('three/addons/controls/OrbitControls.js')
        ]);
    } catch {
        setViewerState('Не удалось загрузить Three.js. Поиск по анатомии доступен ниже.', false, true);
        return;
    }

    let renderer;
    try {
        renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
    } catch {
        setViewerState('WebGL недоступен в этом браузере. Можно выбрать объект через поиск по анатомии.', false, true);
        return;
    }
    let root;
    try {
        const model = await new GLTFLoader().loadAsync('/models/scene.glb');
        root = model.scene;
        if (new THREE.Box3().setFromObject(root).isEmpty()) throw new Error('Empty scene');
    } catch {
        renderer.dispose();
        setViewerState('Не удалось загрузить анатомическую модель. Поиск по анатомии доступен ниже.', false, true);
        return;
    }

    const scene = new THREE.Scene();
    scene.add(root, new THREE.HemisphereLight(0xe6efff, 0x536b80, 2.4));
    for (const direction of [1, -1]) {
        const light = new THREE.DirectionalLight(0xffffff, 1.7);
        light.position.set(25, 40, direction * 50);
        scene.add(light);
    }

    const camera = new THREE.PerspectiveCamera(38, 1);
    const canvas = renderer.domElement;
    canvas.setAttribute('aria-label', 'Интерактивная 3D-модель мышц');
    viewport.append(canvas);
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    const controls = new OrbitControls(camera, canvas);
    controls.enablePan = false;
    controls.minPolarAngle = Math.PI * .1;
    controls.maxPolarAngle = Math.PI * .9;

    const bounds = new THREE.Box3().setFromObject(root);
    const center = bounds.getCenter(new THREE.Vector3());
    const size = bounds.getSize(new THREE.Vector3());
    const radius = size.length() / 2;
    const half = Math.tan(THREE.MathUtils.degToRad(camera.fov / 2));
    let fitted = true, side = 1, interrupted = false;
    const direction = new THREE.Vector3();

    function draw() {
        if (interrupted) return;
        renderer.render(scene, camera);
        direction.subVectors(camera.position, controls.target).normalize();
        const distance = camera.position.distanceTo(controls.target);
        $('view-front').setAttribute('aria-pressed', String(direction.z > .996));
        $('view-back').setAttribute('aria-pressed', String(direction.z < -.996));
        $('bd-zoom-in').disabled = distance <= controls.minDistance * 1.001;
        $('bd-zoom-out').disabled = distance >= controls.maxDistance * .999;
    }
    function fitDistance() {
        return Math.max(size.y / (2 * half), size.x / (2 * half * camera.aspect)) * 1.13 + size.z / 2;
    }
    function view(sign, reset = false) {
        side = sign;
        const distance = reset ? fitDistance() : camera.position.distanceTo(controls.target);
        if (reset) fitted = true;
        controls.target.copy(center);
        camera.position.copy(center).addScaledVector(new THREE.Vector3(0, 0, side), distance);
        controls.update();
        draw();
    }
    function resize() {
        const { clientWidth: width, clientHeight: height } = viewport;
        if (!width || !height || interrupted) return;
        camera.aspect = width / height;
        camera.near = Math.max(radius / 1000, .001);
        camera.far = fitDistance() * 7;
        camera.updateProjectionMatrix();
        controls.minDistance = radius * .38;
        controls.maxDistance = fitDistance() * 2.75;
        renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
        renderer.setSize(width, height, false);
        if (fitted) view(side, true);
        else { controls.update(); draw(); }
    }
    function zoom(multiplier) {
        fitted = false;
        direction.subVectors(camera.position, controls.target);
        const next = THREE.MathUtils.clamp(direction.length() * multiplier, controls.minDistance, controls.maxDistance);
        camera.position.copy(controls.target).add(direction.setLength(next));
        controls.update();
        draw();
    }

    const backup = new Map();
    const marked = new THREE.MeshStandardMaterial({ color: 0x23a5ff, emissive: 0x084f99, emissiveIntensity: .46, roughness: .65 });
    function highlight(objectName, reveal = false) {
        for (const [mesh, material] of backup) mesh.material = material;
        backup.clear();
        const node = objectName && root.getObjectByName(objectName);
        if (node) {
            node.traverse(mesh => {
                if (!mesh.isMesh) return;
                backup.set(mesh, mesh.material);
                mesh.material = Array.isArray(mesh.material) ? mesh.material.map(() => marked) : marked;
            });
            if (reveal) {
                const position = new THREE.Box3().setFromObject(node).getCenter(new THREE.Vector3());
                view(position.z < center.z ? -1 : 1);
            }
        }
        draw();
    }

    const raycaster = new THREE.Raycaster();
    const pointer = new THREE.Vector2();
    function pick(event) {
        const rect = canvas.getBoundingClientRect();
        pointer.set((event.clientX - rect.left) / rect.width * 2 - 1, 1 - (event.clientY - rect.top) / rect.height * 2);
        raycaster.setFromCamera(pointer, camera);
        const front = raycaster.intersectObject(root, true)[0];
        for (let node = front?.object; node && node !== root; node = node.parent) {
            const part = parts.get(node.name);
            if (part) { choose(part); return; }
        }
    }

    const pointers = new Set();
    let tap;
    canvas.addEventListener('pointerdown', event => {
        pointers.add(event.pointerId);
        tap = pointers.size === 1 && event.button === 0 ?
            { id: event.pointerId, x: event.clientX, y: event.clientY } : null;
    });
    function moved(event) {
        return tap && (Math.hypot(event.clientX - tap.x, event.clientY - tap.y) > 6 || event.pointerId !== tap.id);
    }
    canvas.addEventListener('pointermove', event => { if (moved(event)) tap = null; });
    canvas.addEventListener('pointerup', event => {
        if (tap && !moved(event) && pointers.size === 1) pick(event);
        pointers.delete(event.pointerId);
        tap = null;
    });
    canvas.addEventListener('pointercancel', event => {
        pointers.delete(event.pointerId);
        tap = null;
    });

    controls.addEventListener('start', () => { fitted = false; });
    controls.addEventListener('change', draw);
    canvas.addEventListener('webglcontextlost', event => {
        event.preventDefault();
        interrupted = true;
        controls.enabled = false;
        setViewerState('Браузер прервал отрисовку модели. Ожидаем восстановления WebGL.', false, true);
    });
    canvas.addEventListener('webglcontextrestored', () => {
        interrupted = false;
        controls.enabled = true;
        setViewerState('Модель восстановлена.', true);
        resize();
    });
    $('view-front').onclick = () => view(1);
    $('view-back').onclick = () => view(-1);
    $('reset-camera').onclick = () => view(1, true);
    $('bd-zoom-in').onclick = () => zoom(.82);
    $('bd-zoom-out').onclick = () => zoom(1 / .82);
    viewer = { highlight };
    setViewerState('Модель загружена.', true);
    new ResizeObserver(resize).observe(viewport);
    resize();
    if (selected) highlight(selected.objectName, true);
}

$('search').addEventListener('input', renderList);
region.addEventListener('change', renderList);
$('clear-selection').addEventListener('click', () => {
    clearSelection();
    $('muscle-title').focus({ preventScroll: true });
});
retry.addEventListener('click', () => location.reload());
await Promise.all([loadCatalog(), loadViewer()]);

