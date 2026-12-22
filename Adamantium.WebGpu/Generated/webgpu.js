// Written by Adamantium.WebGpu.Generator from page.js and webgpu.idl.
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

const names = {
    PredefinedColorSpace: ['srgb', 'srgb-linear', 'display-p3', 'display-p3-linear'],
    CanvasToneMappingMode: ['standard', 'extended'],
    GPUFeatureName: ['core-features-and-limits', 'depth-clip-control', 'depth32float-stencil8', 'texture-compression-bc', 'texture-compression-bc-sliced-3d', 'texture-compression-etc2', 'texture-compression-astc', 'texture-compression-astc-sliced-3d', 'timestamp-query', 'indirect-first-instance', 'shader-f16', 'rg11b10ufloat-renderable', 'bgra8unorm-storage', 'float32-filterable', 'float32-blendable', 'clip-distances', 'dual-source-blending', 'subgroups', 'texture-formats-tier1', 'texture-formats-tier2', 'primitive-index', 'texture-component-swizzle', 'subgroup-size-control', 'texture-compression-unaligned', 'atomic-vec2u-min-max'],
    GPUPowerPreference: ['low-power', 'high-performance'],
    GPUBufferMapState: ['unmapped', 'pending', 'mapped'],
    GPUTextureDimension: ['1d', '2d', '3d'],
    GPUTextureViewDimension: ['1d', '2d', '2d-array', 'cube', 'cube-array', '3d'],
    GPUTextureAspect: ['all', 'stencil-only', 'depth-only'],
    GPUTextureFormat: ['r8unorm', 'r8snorm', 'r8uint', 'r8sint', 'r16unorm', 'r16snorm', 'r16uint', 'r16sint', 'r16float', 'rg8unorm', 'rg8snorm', 'rg8uint', 'rg8sint', 'r32uint', 'r32sint', 'r32float', 'rg16unorm', 'rg16snorm', 'rg16uint', 'rg16sint', 'rg16float', 'rgba8unorm', 'rgba8unorm-srgb', 'rgba8snorm', 'rgba8uint', 'rgba8sint', 'bgra8unorm', 'bgra8unorm-srgb', 'rgb9e5ufloat', 'rgb10a2uint', 'rgb10a2unorm', 'rg11b10ufloat', 'rg32uint', 'rg32sint', 'rg32float', 'rgba16unorm', 'rgba16snorm', 'rgba16uint', 'rgba16sint', 'rgba16float', 'rgba32uint', 'rgba32sint', 'rgba32float', 'stencil8', 'depth16unorm', 'depth24plus', 'depth24plus-stencil8', 'depth32float', 'depth32float-stencil8', 'bc1-rgba-unorm', 'bc1-rgba-unorm-srgb', 'bc2-rgba-unorm', 'bc2-rgba-unorm-srgb', 'bc3-rgba-unorm', 'bc3-rgba-unorm-srgb', 'bc4-r-unorm', 'bc4-r-snorm', 'bc5-rg-unorm', 'bc5-rg-snorm', 'bc6h-rgb-ufloat', 'bc6h-rgb-float', 'bc7-rgba-unorm', 'bc7-rgba-unorm-srgb', 'etc2-rgb8unorm', 'etc2-rgb8unorm-srgb', 'etc2-rgb8a1unorm', 'etc2-rgb8a1unorm-srgb', 'etc2-rgba8unorm', 'etc2-rgba8unorm-srgb', 'eac-r11unorm', 'eac-r11snorm', 'eac-rg11unorm', 'eac-rg11snorm', 'astc-4x4-unorm', 'astc-4x4-unorm-srgb', 'astc-5x4-unorm', 'astc-5x4-unorm-srgb', 'astc-5x5-unorm', 'astc-5x5-unorm-srgb', 'astc-6x5-unorm', 'astc-6x5-unorm-srgb', 'astc-6x6-unorm', 'astc-6x6-unorm-srgb', 'astc-8x5-unorm', 'astc-8x5-unorm-srgb', 'astc-8x6-unorm', 'astc-8x6-unorm-srgb', 'astc-8x8-unorm', 'astc-8x8-unorm-srgb', 'astc-10x5-unorm', 'astc-10x5-unorm-srgb', 'astc-10x6-unorm', 'astc-10x6-unorm-srgb', 'astc-10x8-unorm', 'astc-10x8-unorm-srgb', 'astc-10x10-unorm', 'astc-10x10-unorm-srgb', 'astc-12x10-unorm', 'astc-12x10-unorm-srgb', 'astc-12x12-unorm', 'astc-12x12-unorm-srgb'],
    GPUAddressMode: ['clamp-to-edge', 'repeat', 'mirror-repeat'],
    GPUFilterMode: ['nearest', 'linear'],
    GPUMipmapFilterMode: ['nearest', 'linear'],
    GPUCompareFunction: ['never', 'less', 'equal', 'less-equal', 'greater', 'not-equal', 'greater-equal', 'always'],
    GPUBufferBindingType: ['uniform', 'storage', 'read-only-storage'],
    GPUSamplerBindingType: ['filtering', 'non-filtering', 'comparison'],
    GPUTextureSampleType: ['float', 'unfilterable-float', 'depth', 'sint', 'uint'],
    GPUStorageTextureAccess: ['write-only', 'read-only', 'read-write'],
    GPUCompilationMessageType: ['error', 'warning', 'info'],
    GPUAutoLayoutMode: ['auto'],
    GPUPrimitiveTopology: ['point-list', 'line-list', 'line-strip', 'triangle-list', 'triangle-strip'],
    GPUFrontFace: ['ccw', 'cw'],
    GPUCullMode: ['none', 'front', 'back'],
    GPUBlendFactor: ['zero', 'one', 'src', 'one-minus-src', 'src-alpha', 'one-minus-src-alpha', 'dst', 'one-minus-dst', 'dst-alpha', 'one-minus-dst-alpha', 'src-alpha-saturated', 'constant', 'one-minus-constant', 'src1', 'one-minus-src1', 'src1-alpha', 'one-minus-src1-alpha'],
    GPUBlendOperation: ['add', 'subtract', 'reverse-subtract', 'min', 'max'],
    GPUStencilOperation: ['keep', 'zero', 'replace', 'invert', 'increment-clamp', 'decrement-clamp', 'increment-wrap', 'decrement-wrap'],
    GPUIndexFormat: ['uint16', 'uint32'],
    GPUVertexFormat: ['uint8', 'uint8x2', 'uint8x4', 'sint8', 'sint8x2', 'sint8x4', 'unorm8', 'unorm8x2', 'unorm8x4', 'snorm8', 'snorm8x2', 'snorm8x4', 'uint16', 'uint16x2', 'uint16x4', 'sint16', 'sint16x2', 'sint16x4', 'unorm16', 'unorm16x2', 'unorm16x4', 'snorm16', 'snorm16x2', 'snorm16x4', 'float16', 'float16x2', 'float16x4', 'float32', 'float32x2', 'float32x3', 'float32x4', 'uint32', 'uint32x2', 'uint32x3', 'uint32x4', 'sint32', 'sint32x2', 'sint32x3', 'sint32x4', 'unorm10-10-10-2', 'unorm8x4-bgra', 'snorm10-10-10-2'],
    GPUVertexStepMode: ['vertex', 'instance'],
    GPULoadOp: ['load', 'clear'],
    GPUStoreOp: ['store', 'discard'],
    GPUQueryType: ['occlusion', 'timestamp'],
    GPUCanvasAlphaMode: ['opaque', 'premultiplied'],
    GPUDeviceLostReason: ['unknown', 'destroyed'],
    GPUErrorFilter: ['validation', 'out-of-memory', 'internal'],
};

const readPredefinedColorSpace = () => names.PredefinedColorSpace[int()];
const readCanvasToneMappingMode = () => names.CanvasToneMappingMode[int()];
const readFeatureName = () => names.GPUFeatureName[int()];
const readPowerPreference = () => names.GPUPowerPreference[int()];
const readBufferMapState = () => names.GPUBufferMapState[int()];
const readTextureDimension = () => names.GPUTextureDimension[int()];
const readTextureViewDimension = () => names.GPUTextureViewDimension[int()];
const readTextureAspect = () => names.GPUTextureAspect[int()];
const readTextureFormat = () => names.GPUTextureFormat[int()];
const readAddressMode = () => names.GPUAddressMode[int()];
const readFilterMode = () => names.GPUFilterMode[int()];
const readMipmapFilterMode = () => names.GPUMipmapFilterMode[int()];
const readCompareFunction = () => names.GPUCompareFunction[int()];
const readBufferBindingType = () => names.GPUBufferBindingType[int()];
const readSamplerBindingType = () => names.GPUSamplerBindingType[int()];
const readTextureSampleType = () => names.GPUTextureSampleType[int()];
const readStorageTextureAccess = () => names.GPUStorageTextureAccess[int()];
const readCompilationMessageType = () => names.GPUCompilationMessageType[int()];
const readAutoLayoutMode = () => names.GPUAutoLayoutMode[int()];
const readPrimitiveTopology = () => names.GPUPrimitiveTopology[int()];
const readFrontFace = () => names.GPUFrontFace[int()];
const readCullMode = () => names.GPUCullMode[int()];
const readBlendFactor = () => names.GPUBlendFactor[int()];
const readBlendOperation = () => names.GPUBlendOperation[int()];
const readStencilOperation = () => names.GPUStencilOperation[int()];
const readIndexFormat = () => names.GPUIndexFormat[int()];
const readVertexFormat = () => names.GPUVertexFormat[int()];
const readVertexStepMode = () => names.GPUVertexStepMode[int()];
const readLoadOp = () => names.GPULoadOp[int()];
const readStoreOp = () => names.GPUStoreOp[int()];
const readQueryType = () => names.GPUQueryType[int()];
const readCanvasAlphaMode = () => names.GPUCanvasAlphaMode[int()];
const readDeviceLostReason = () => names.GPUDeviceLostReason[int()];
const readErrorFilter = () => names.GPUErrorFilter[int()];
const readColorDict = () => ({ r: double(), g: double(), b: double(), a: double() });
const readOrigin2DDict = () => ({ x: uint(), y: uint() });
const readOrigin3DDict = () => ({ x: uint(), y: uint(), z: uint() });
const readExtent3DDict = () => ({ width: uint(), height: uint(), depthOrArrayLayers: uint() });
const readCanvasToneMapping = () => ({ mode: readCanvasToneMappingMode() });
const readObjectDescriptorBase = () => ({ label: text() });
const readRequestAdapterOptions = () => ({ featureLevel: text(), powerPreference: optional(readPowerPreference), forceFallbackAdapter: boolean(), xrCompatible: boolean() });
const readDeviceDescriptor = () => ({ label: text(), requiredFeatures: list(readFeatureName), requiredLimits: map(ulong), defaultQueue: optional(readQueueDescriptor) });
const readBufferDescriptor = () => ({ label: text(), size: ulong(), usage: uint(), mappedAtCreation: boolean() });
const readTextureDescriptor = () => ({ label: text(), size: readExtent3DDict(), mipLevelCount: uint(), sampleCount: uint(), dimension: readTextureDimension(), format: readTextureFormat(), usage: uint(), viewFormats: list(readTextureFormat), textureBindingViewDimension: optional(readTextureViewDimension) });
const readTextureViewDescriptor = () => ({ label: text(), format: optional(readTextureFormat), dimension: optional(readTextureViewDimension), usage: uint(), aspect: readTextureAspect(), baseMipLevel: uint(), mipLevelCount: optional(uint), baseArrayLayer: uint(), arrayLayerCount: optional(uint), swizzle: text() });
const readExternalTextureDescriptor = () => ({ label: text(), source: object(), colorSpace: readPredefinedColorSpace() });
const readSamplerDescriptor = () => ({ label: text(), addressModeU: readAddressMode(), addressModeV: readAddressMode(), addressModeW: readAddressMode(), magFilter: readFilterMode(), minFilter: readFilterMode(), mipmapFilter: readMipmapFilterMode(), lodMinClamp: float(), lodMaxClamp: float(), compare: optional(readCompareFunction), maxAnisotropy: uint() });
const readBindGroupLayoutDescriptor = () => ({ label: text(), entries: list(readBindGroupLayoutEntry) });
const readBindGroupLayoutEntry = () => ({ binding: uint(), visibility: uint(), buffer: optional(readBufferBindingLayout), sampler: optional(readSamplerBindingLayout), texture: optional(readTextureBindingLayout), storageTexture: optional(readStorageTextureBindingLayout), externalTexture: optional(readExternalTextureBindingLayout) });
const readBufferBindingLayout = () => ({ type: readBufferBindingType(), hasDynamicOffset: boolean(), minBindingSize: ulong() });
const readSamplerBindingLayout = () => ({ type: readSamplerBindingType() });
const readTextureBindingLayout = () => ({ sampleType: readTextureSampleType(), viewDimension: readTextureViewDimension(), multisampled: boolean() });
const readStorageTextureBindingLayout = () => ({ access: readStorageTextureAccess(), format: readTextureFormat(), viewDimension: readTextureViewDimension() });
const readExternalTextureBindingLayout = () => ({  });
const readBindGroupDescriptor = () => ({ label: text(), layout: object(), entries: list(readBindGroupEntry) });
const readBindGroupEntry = () => ({ binding: uint(), resource: readBindingResource() });
const readBufferBinding = () => ({ buffer: object(), offset: ulong(), size: optional(ulong) });
const readPipelineLayoutDescriptor = () => ({ label: text(), bindGroupLayouts: list(object), immediateSize: uint() });
const readShaderModuleDescriptor = () => ({ label: text(), code: text(), compilationHints: list(readShaderModuleCompilationHint) });
const readShaderModuleCompilationHint = () => ({ entryPoint: text(), layout: optional(readPipelineLayoutOrAutoLayoutMode) });
const readPipelineDescriptorBase = () => ({ label: text(), layout: readPipelineLayoutOrAutoLayoutMode() });
const readProgrammableStage = () => ({ module: object(), entryPoint: text(), constants: map(double) });
const readComputePipelineDescriptor = () => ({ label: text(), layout: readPipelineLayoutOrAutoLayoutMode(), compute: readProgrammableStage() });
const readRenderPipelineDescriptor = () => ({ label: text(), layout: readPipelineLayoutOrAutoLayoutMode(), vertex: readVertexState(), primitive: optional(readPrimitiveState), depthStencil: optional(readDepthStencilState), multisample: optional(readMultisampleState), fragment: optional(readFragmentState) });
const readPrimitiveState = () => ({ topology: readPrimitiveTopology(), stripIndexFormat: optional(readIndexFormat), frontFace: readFrontFace(), cullMode: readCullMode(), unclippedDepth: boolean() });
const readMultisampleState = () => ({ count: uint(), mask: uint(), alphaToCoverageEnabled: boolean() });
const readFragmentState = () => ({ module: object(), entryPoint: text(), constants: map(double), targets: listOfOptional(readColorTargetState) });
const readColorTargetState = () => ({ format: readTextureFormat(), blend: optional(readBlendState), writeMask: uint() });
const readBlendState = () => ({ color: readBlendComponent(), alpha: readBlendComponent() });
const readBlendComponent = () => ({ operation: readBlendOperation(), srcFactor: readBlendFactor(), dstFactor: readBlendFactor() });
const readDepthStencilState = () => ({ format: readTextureFormat(), depthWriteEnabled: optional(boolean), depthCompare: optional(readCompareFunction), stencilFront: optional(readStencilFaceState), stencilBack: optional(readStencilFaceState), stencilReadMask: uint(), stencilWriteMask: uint(), depthBias: int(), depthBiasSlopeScale: float(), depthBiasClamp: float() });
const readStencilFaceState = () => ({ compare: readCompareFunction(), failOp: readStencilOperation(), depthFailOp: readStencilOperation(), passOp: readStencilOperation() });
const readVertexState = () => ({ module: object(), entryPoint: text(), constants: map(double), buffers: listOfOptional(readVertexBufferLayout) });
const readVertexBufferLayout = () => ({ arrayStride: ulong(), stepMode: readVertexStepMode(), attributes: list(readVertexAttribute) });
const readVertexAttribute = () => ({ format: readVertexFormat(), offset: ulong(), shaderLocation: uint() });
const readTexelCopyBufferLayout = () => ({ offset: ulong(), bytesPerRow: optional(uint), rowsPerImage: optional(uint) });
const readTexelCopyBufferInfo = () => ({ offset: ulong(), bytesPerRow: optional(uint), rowsPerImage: optional(uint), buffer: object() });
const readTexelCopyTextureInfo = () => ({ texture: object(), mipLevel: uint(), origin: readOrigin3DDict(), aspect: readTextureAspect() });
const readCopyExternalImageDestInfo = () => ({ texture: object(), mipLevel: uint(), origin: readOrigin3DDict(), aspect: readTextureAspect(), colorSpace: readPredefinedColorSpace(), premultipliedAlpha: boolean() });
const readCopyExternalImageSourceInfo = () => ({ source: object(), origin: readOrigin2DDict(), flipY: boolean() });
const readCommandBufferDescriptor = () => ({ label: text() });
const readCommandEncoderDescriptor = () => ({ label: text() });
const readComputePassTimestampWrites = () => ({ querySet: object(), beginningOfPassWriteIndex: optional(uint), endOfPassWriteIndex: optional(uint) });
const readComputePassDescriptor = () => ({ label: text(), timestampWrites: optional(readComputePassTimestampWrites) });
const readRenderPassTimestampWrites = () => ({ querySet: object(), beginningOfPassWriteIndex: optional(uint), endOfPassWriteIndex: optional(uint) });
const readRenderPassDescriptor = () => ({ label: text(), colorAttachments: listOfOptional(readRenderPassColorAttachment), depthStencilAttachment: optional(readRenderPassDepthStencilAttachment), occlusionQuerySet: object(), timestampWrites: optional(readRenderPassTimestampWrites), maxDrawCount: ulong() });
const readRenderPassColorAttachment = () => ({ view: readTextureOrTextureView(), depthSlice: optional(uint), resolveTarget: optional(readTextureOrTextureView), clearValue: optional(readColorDict), loadOp: readLoadOp(), storeOp: readStoreOp() });
const readRenderPassDepthStencilAttachment = () => ({ view: readTextureOrTextureView(), depthClearValue: optional(float), depthLoadOp: optional(readLoadOp), depthStoreOp: optional(readStoreOp), depthReadOnly: boolean(), stencilClearValue: uint(), stencilLoadOp: optional(readLoadOp), stencilStoreOp: optional(readStoreOp), stencilReadOnly: boolean() });
const readRenderPassLayout = () => ({ label: text(), colorFormats: listOfOptional(readTextureFormat), depthStencilFormat: optional(readTextureFormat), sampleCount: uint() });
const readRenderBundleDescriptor = () => ({ label: text() });
const readRenderBundleEncoderDescriptor = () => ({ label: text(), colorFormats: listOfOptional(readTextureFormat), depthStencilFormat: optional(readTextureFormat), sampleCount: uint(), depthReadOnly: boolean(), stencilReadOnly: boolean() });
const readQueueDescriptor = () => ({ label: text() });
const readQuerySetDescriptor = () => ({ label: text(), type: readQueryType(), count: uint() });
const readCanvasConfiguration = () => ({ device: object(), format: readTextureFormat(), usage: uint(), viewFormats: list(readTextureFormat), colorSpace: readPredefinedColorSpace(), toneMapping: optional(readCanvasToneMapping), alphaMode: readCanvasAlphaMode() });
const readBindingResource = oneOf([object, object, object, object, readBufferBinding, object]);
const readPipelineLayoutOrAutoLayoutMode = oneOf([object, readAutoLayoutMode]);
const readTextureOrTextureView = oneOf([object, object]);

const commands = [
    undefined,
    release,
    function objectBaseSetLabel() { object().label = text(); },
    function gpuWgslLanguageFeatures() { const self = object(), id = int(); objects[id] = self.wgslLanguageFeatures; },
    function gpuRequestAdapter() { return object().requestAdapter(optional(readRequestAdapterOptions)); },
    function adapterFeatures() { const self = object(), id = int(); objects[id] = self.features; },
    function adapterLimits() { const self = object(), id = int(); objects[id] = self.limits; },
    function adapterInfo() { const self = object(), id = int(); objects[id] = self.info; },
    function adapterRequestDevice() { return object().requestDevice(optional(readDeviceDescriptor)); },
    function deviceFeatures() { const self = object(), id = int(); objects[id] = self.features; },
    function deviceLimits() { const self = object(), id = int(); objects[id] = self.limits; },
    function deviceAdapterInfo() { const self = object(), id = int(); objects[id] = self.adapterInfo; },
    function deviceQueue() { const self = object(), id = int(); objects[id] = self.queue; },
    function deviceLost() { return object().lost; },
    function deviceDestroy() { object().destroy(); },
    function deviceCreateBuffer() { const self = object(), id = int(); objects[id] = self.createBuffer(readBufferDescriptor()); },
    function deviceCreateTexture() { const self = object(), id = int(); objects[id] = self.createTexture(readTextureDescriptor()); },
    function deviceCreateSampler() { const self = object(), id = int(); objects[id] = self.createSampler(optional(readSamplerDescriptor)); },
    function deviceImportExternalTexture() { const self = object(), id = int(); objects[id] = self.importExternalTexture(readExternalTextureDescriptor()); },
    function deviceCreateBindGroupLayout() { const self = object(), id = int(); objects[id] = self.createBindGroupLayout(readBindGroupLayoutDescriptor()); },
    function deviceCreatePipelineLayout() { const self = object(), id = int(); objects[id] = self.createPipelineLayout(readPipelineLayoutDescriptor()); },
    function deviceCreateBindGroup() { const self = object(), id = int(); objects[id] = self.createBindGroup(readBindGroupDescriptor()); },
    function deviceCreateShaderModule() { const self = object(), id = int(); objects[id] = self.createShaderModule(readShaderModuleDescriptor()); },
    function deviceCreateComputePipeline() { const self = object(), id = int(); objects[id] = self.createComputePipeline(readComputePipelineDescriptor()); },
    function deviceCreateRenderPipeline() { const self = object(), id = int(); objects[id] = self.createRenderPipeline(readRenderPipelineDescriptor()); },
    function deviceCreateComputePipelineAsync() { return object().createComputePipelineAsync(readComputePipelineDescriptor()); },
    function deviceCreateRenderPipelineAsync() { return object().createRenderPipelineAsync(readRenderPipelineDescriptor()); },
    function deviceCreateCommandEncoder() { const self = object(), id = int(); objects[id] = self.createCommandEncoder(optional(readCommandEncoderDescriptor)); },
    function deviceCreateRenderBundleEncoder() { const self = object(), id = int(); objects[id] = self.createRenderBundleEncoder(readRenderBundleEncoderDescriptor()); },
    function deviceCreateQuerySet() { const self = object(), id = int(); objects[id] = self.createQuerySet(readQuerySetDescriptor()); },
    function devicePushErrorScope() { object().pushErrorScope(readErrorFilter()); },
    function devicePopErrorScope() { return object().popErrorScope(); },
    function bufferMapAsync() { return mapBuffer(object(), uint(), ulong(), optional(ulong)); },
    function bufferUnmap() { object().unmap(); },
    function bufferDestroy() { object().destroy(); },
    function textureCreateView() { const self = object(), id = int(); objects[id] = self.createView(optional(readTextureViewDescriptor)); },
    function textureDestroy() { object().destroy(); },
    function shaderModuleGetCompilationInfo() { return object().getCompilationInfo(); },
    function pipelineBaseGetBindGroupLayout() { const self = object(), id = int(); objects[id] = self.getBindGroupLayout(uint()); },
    function commandEncoderBeginRenderPass() { const self = object(), id = int(); objects[id] = self.beginRenderPass(readRenderPassDescriptor()); },
    function commandEncoderBeginComputePass() { const self = object(), id = int(); objects[id] = self.beginComputePass(optional(readComputePassDescriptor)); },
    function commandEncoderCopyBufferToBuffer() { object().copyBufferToBuffer(object(), object(), optional(ulong)); },
    function commandEncoderCopyBufferToBuffer2() { object().copyBufferToBuffer(object(), ulong(), object(), ulong(), optional(ulong)); },
    function commandEncoderCopyBufferToTexture() { object().copyBufferToTexture(readTexelCopyBufferInfo(), readTexelCopyTextureInfo(), readExtent3DDict()); },
    function commandEncoderCopyTextureToBuffer() { object().copyTextureToBuffer(readTexelCopyTextureInfo(), readTexelCopyBufferInfo(), readExtent3DDict()); },
    function commandEncoderCopyTextureToTexture() { object().copyTextureToTexture(readTexelCopyTextureInfo(), readTexelCopyTextureInfo(), readExtent3DDict()); },
    function commandEncoderClearBuffer() { object().clearBuffer(object(), ulong(), optional(ulong)); },
    function commandEncoderResolveQuerySet() { object().resolveQuerySet(object(), uint(), uint(), object(), ulong()); },
    function commandEncoderFinish() { const self = object(), id = int(); objects[id] = self.finish(optional(readCommandBufferDescriptor)); },
    function bindingCommandsMixinSetBindGroup() { object().setBindGroup(uint(), object(), u32, words(), count); },
    function bindingCommandsMixinSetImmediates() { object().setImmediates(uint(), bytes()); },
    function debugCommandsMixinPushDebugGroup() { object().pushDebugGroup(text()); },
    function debugCommandsMixinPopDebugGroup() { object().popDebugGroup(); },
    function debugCommandsMixinInsertDebugMarker() { object().insertDebugMarker(text()); },
    function computePassEncoderSetPipeline() { object().setPipeline(object()); },
    function computePassEncoderDispatchWorkgroups() { object().dispatchWorkgroups(uint(), uint(), uint()); },
    function computePassEncoderDispatchWorkgroupsIndirect() { object().dispatchWorkgroupsIndirect(object(), ulong()); },
    function computePassEncoderEnd() { object().end(); },
    function renderPassEncoderSetViewport() { object().setViewport(float(), float(), float(), float(), float(), float()); },
    function renderPassEncoderSetScissorRect() { object().setScissorRect(uint(), uint(), uint(), uint()); },
    function renderPassEncoderSetBlendConstant() { object().setBlendConstant(readColorDict()); },
    function renderPassEncoderSetStencilReference() { object().setStencilReference(uint()); },
    function renderPassEncoderBeginOcclusionQuery() { object().beginOcclusionQuery(uint()); },
    function renderPassEncoderEndOcclusionQuery() { object().endOcclusionQuery(); },
    function renderPassEncoderExecuteBundles() { object().executeBundles(list(object)); },
    function renderPassEncoderEnd() { object().end(); },
    function renderCommandsMixinSetPipeline() { object().setPipeline(object()); },
    function renderCommandsMixinSetIndexBuffer() { object().setIndexBuffer(object(), readIndexFormat(), ulong(), optional(ulong)); },
    function renderCommandsMixinSetVertexBuffer() { object().setVertexBuffer(uint(), object(), ulong(), optional(ulong)); },
    function renderCommandsMixinDraw() { object().draw(uint(), uint(), uint(), uint()); },
    function renderCommandsMixinDrawIndexed() { object().drawIndexed(uint(), uint(), uint(), int(), uint()); },
    function renderCommandsMixinDrawIndirect() { object().drawIndirect(object(), ulong()); },
    function renderCommandsMixinDrawIndexedIndirect() { object().drawIndexedIndirect(object(), ulong()); },
    function renderBundleEncoderFinish() { const self = object(), id = int(); objects[id] = self.finish(optional(readRenderBundleDescriptor)); },
    function queueSubmit() { object().submit(list(object)); },
    function queueOnSubmittedWorkDone() { return object().onSubmittedWorkDone(); },
    function queueWriteBuffer() { object().writeBuffer(object(), ulong(), bytes()); },
    function queueWriteTexture() { object().writeTexture(readTexelCopyTextureInfo(), bytes(), readTexelCopyBufferLayout(), readExtent3DDict()); },
    function queueCopyExternalImageToTexture() { object().copyExternalImageToTexture(readCopyExternalImageSourceInfo(), readCopyExternalImageDestInfo(), readExtent3DDict()); },
    function querySetDestroy() { object().destroy(); },
    function canvasContextCanvas() { const self = object(), id = int(); objects[id] = self.canvas; },
    function canvasContextConfigure() { object().configure(readCanvasConfiguration()); },
    function canvasContextUnconfigure() { object().unconfigure(); },
    function canvasContextGetCurrentTexture() { const self = object(), id = int(); objects[id] = self.getCurrentTexture(); },
];
