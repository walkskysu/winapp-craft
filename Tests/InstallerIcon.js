const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

const icon = fs.readFileSync(path.join(__dirname, '../Platform/WinAppCraft.ico'));
const sizes = new Set([16, 24, 32, 48, 64, 128, 256]);
const frames = new Map();
for (let i = 0; i < icon.readUInt16LE(4); i++) {
    const entry = 6 + i * 16;
    // Windows encodes a 256-pixel dimension as zero.
    const size = icon[entry] || 256;
    const length = icon.readUInt32LE(entry + 8);
    const offset = icon.readUInt32LE(entry + 12);
    assert.equal(icon[entry], icon[entry + 1], 'Expected a square icon');
    assert.ok(length > 0 && offset + length <= icon.length, `Invalid ${size}px icon data`);
    const frame = icon.subarray(offset, offset + length);
    // Check the embedded PNG itself, since Windows selects a frame by its ICO entry.
    assert.equal(frame.toString('ascii', 12, 16), 'IHDR', `Missing ${size}px PNG header`);
    assert.equal(frame.readUInt32BE(16), size, `Wrong width for ${size}px icon`);
    assert.equal(frame.readUInt32BE(20), size, `Wrong height for ${size}px icon`);
    assert.equal(frame[25], 6, `Expected an RGBA PNG for the ${size}px icon`);
    frames.set(size, frame);
}
assert.deepEqual(new Set(frames.keys()), sizes, 'Unexpected WinAppCraft icon sizes');

for (const file of process.argv.slice(2)) {
    const exe = fs.readFileSync(file);
    for (const [size, frame] of frames) {
        assert.ok(exe.includes(frame), `${file} is missing the ${size}px WinAppCraft icon`);
    }
}
