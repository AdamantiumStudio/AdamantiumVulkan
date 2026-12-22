// The page's half of Adamantium.WebGpu. C# writes its WebGPU calls as numbers into memory of the WebAssembly program,
// and execute makes them all in one go. C# knows an object by a number: above zero C# chose it, below zero this script.

const objects = [undefined];
const found = [undefined];
const freeFound = [];
const decoder = new TextDecoder();
const twoWords = new Uint32Array(2);
const oneDouble = new Float64Array(twoWords.buffer);

let heap, i32, u32, f32, u8, at = 0, count = 0;

function open(address, length) {
    const start = address >>> 0;
    heap = globalThis.getDotnetRuntime(0).localHeapViewU8();
    i32 = new Int32Array(heap.buffer, start, length);
    u32 = new Uint32Array(heap.buffer, start, length);
    f32 = new Float32Array(heap.buffer, start, length);
    u8 = new Uint8Array(heap.buffer, start, length * 4);
    at = 0;
}

const objectOf = id => id < 0 ? found[-id] : objects[id];

function give(value) {
    if (value === undefined || value === null) return 0;

    const slot = freeFound.pop() ?? found.length;
    found[slot] = value;
    return -slot;
}

function release() {
    const id = i32[at++];
    if (id > 0) {
        objects[id] = undefined;
    } else {
        found[-id] = undefined;
        freeFound.push(-id);
    }
}

const boolean = () => i32[at++] !== 0;
const int = () => i32[at++];
const uint = () => u32[at++];
const float = () => f32[at++];
const object = () => objectOf(i32[at++]);
const optional = read => i32[at++] !== 0 ? read() : undefined;
const oneOf = readers => () => readers[i32[at++] - 1]();

function ulong() {
    const low = u32[at++];
    return low + u32[at++] * 4294967296;
}

function double() {
    twoWords[0] = u32[at++];
    twoWords[1] = u32[at++];
    return oneDouble[0];
}

function text() {
    const length = i32[at++];
    if (length < 0) return undefined;

    const start = at * 4;
    at += (length + 3) >> 2;
    return decoder.decode(u8.subarray(start, start + length));
}

// Few bytes stand in the commands themselves, many are left where the program has them.
function bytes() {
    const length = u32[at++], address = u32[at++];
    if (address !== 0) return heap.subarray(address, address + length);

    const start = at * 4;
    at += (length + 3) >> 2;
    return u8.subarray(start, start + length);
}

function words() {
    count = u32[at++];
    const start = at;
    at += count;
    return start;
}

function list(read) {
    const items = new Array(u32[at++]);
    for (let i = 0; i < items.length; i++) items[i] = read();
    return items;
}

const listOfOptional = read => list(() => optional(read));

function map(read) {
    const items = {};
    for (let left = u32[at++]; left > 0; left--) {
        const key = text();
        items[key] = read();
    }

    return items;
}

// A buffer's mapped bytes are given out once for a mapping, so they are kept for every copy from or into it.
const mappings = new WeakMap();

function mapBuffer(buffer, mode, offset, size) {
    mappings.set(buffer, { offset, size });
    return buffer.mapAsync(mode, offset, size);
}

function mappedBytes(buffer, offset, length) {
    const mapping = mappings.get(buffer) ?? { offset: 0 };
    if (!mapping.bytes?.byteLength) mapping.bytes = buffer.getMappedRange(mapping.offset, mapping.size);
    mappings.set(buffer, mapping);
    return new Uint8Array(mapping.bytes, offset - mapping.offset, length);
}

function run() {
    const command = commands[i32[at++]];
    try {
        return command();
    } catch (error) {
        throw new Error(`${command.name}: ${error.message}`);
    }
}

// Every command says its length first. One that fails does not take the rest with it: the first error is thrown last.
export function execute(address, length) {
    open(address, length);
    let failure;
    while (at < length) {
        const end = at + i32[at++];
        try {
            run();
        } catch (error) {
            failure ??= error;
        }

        at = end;
    }

    if (failure) throw failure;
}

export async function executeAsync(address, length) {
    open(address, length);
    at = 1;
    return give(await run());
}

export const getBoolean = (id, name) => objectOf(id)[name];
export const getNumber = (id, name) => objectOf(id)[name];
export const getText = (id, name) => objectOf(id)[name];
export const getEnum = (id, name, type) => names[type].indexOf(objectOf(id)[name]);
export const callEnum = (id, name, type) => names[type].indexOf(objectOf(id)[name]());
export const getObjects = (id, name) => Array.from(objectOf(id)[name], give);
export const getNames = id => Array.from(objectOf(id));
export const hasName = (id, type, value) => objectOf(id).has(names[type][value]);
export const getTypeName = id => objectOf(id).constructor.name;
export const getGpu = () => give(navigator.gpu);
export const addObject = value => give(value);
export const getCanvasContext = id => give(objectOf(id).getContext('webgpu'));
export const findElement = selector => give(document.querySelector(selector));

export function listenForErrors(id, report) {
    objectOf(id).onuncapturederror = event => report(give(event.error));
}

export function readMapped(id, offset, address, length) {
    globalThis.getDotnetRuntime(0).localHeapViewU8().set(mappedBytes(objectOf(id), offset, length), address >>> 0);
}

export function writeMapped(id, offset, address, length) {
    const start = address >>> 0;
    const memory = globalThis.getDotnetRuntime(0).localHeapViewU8();
    mappedBytes(objectOf(id), offset, length).set(memory.subarray(start, start + length));
}
