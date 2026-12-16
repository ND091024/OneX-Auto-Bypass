from pathlib import Path
import hashlib
import json
import struct
import sys
import xml.etree.ElementTree as ET


def sha(data):
    return hashlib.sha256(data).hexdigest()


def source_icons(path):
    data = path.read_bytes()
    reserved, kind, count = struct.unpack_from('<HHH', data)
    assert (reserved, kind, count) == (0, 1, 9)
    frames = []
    for index in range(count):
        w, h, colors, zero, planes, bits, length, offset = struct.unpack_from('<BBBBHHII', data, 6 + 16 * index)
        payload = data[offset:offset + length]
        assert len(payload) == length
        frames.append(dict(width=w or 256, height=h or 256, planes=planes,
                           bits=bits, length=length, sha256=sha(payload), payload=payload))
    assert [x['width'] for x in frames] == [16, 20, 24, 32, 40, 48, 64, 128, 256]
    return frames


def inspect_pe(path, source, expected_level, with_managed_icon):
    data = path.read_bytes()
    assert data[:2] == b'MZ'
    pe = struct.unpack_from('<I', data, 0x3C)[0]
    assert data[pe:pe + 4] == b'PE\0\0'
    machine, section_count = struct.unpack_from('<HH', data, pe + 4)
    optional_size = struct.unpack_from('<H', data, pe + 20)[0]
    optional = pe + 24
    magic = struct.unpack_from('<H', data, optional)[0]
    assert machine == 0x8664 and magic == 0x20B
    directory = optional + 112
    resource_rva, resource_size = struct.unpack_from('<II', data, directory + 2 * 8)
    sections = []
    for index in range(section_count):
        entry = optional + optional_size + 40 * index
        virtual_size, rva, raw_size, raw_offset = struct.unpack_from('<IIII', data, entry + 8)
        sections.append((rva, virtual_size, raw_offset, raw_size))

    def file_offset(rva, length=1):
        for start, virtual_size, raw_offset, raw_size in sections:
            relative = rva - start
            if 0 <= relative < max(virtual_size, raw_size):
                assert relative + length <= raw_size
                assert raw_offset + relative + length <= len(data)
                return raw_offset + relative
        raise ValueError('RVA is not file-backed: ' + hex(rva))

    base = file_offset(resource_rva, resource_size)
    leaves = []

    def walk(relative, parts):
        assert len(parts) < 4
        named, numeric = struct.unpack_from('<HH', data, base + relative + 12)
        for index in range(named + numeric):
            name, target = struct.unpack_from('<II', data, base + relative + 16 + 8 * index)
            if name & 0x80000000:
                string_offset = base + (name & 0x7FFFFFFF)
                chars = struct.unpack_from('<H', data, string_offset)[0]
                name = data[string_offset + 2:string_offset + 2 + chars * 2].decode('utf-16-le')
            if target & 0x80000000:
                walk(target & 0x7FFFFFFF, parts + [name])
            else:
                rva, size, code_page, reserved = struct.unpack_from('<IIII', data, base + target)
                offset = file_offset(rva, size)
                leaves.append((parts + [name], data[offset:offset + size]))

    walk(0, [])
    icons = {tuple(parts[1:]): blob for parts, blob in leaves if parts[0] == 3}
    groups = [(parts, blob) for parts, blob in leaves if parts[0] == 14]
    assert len(icons) == 9, len(icons)
    assert len(groups) == 1, len(groups)
    group_path, group = groups[0]
    reserved, kind, count = struct.unpack_from('<HHH', group)
    assert (reserved, kind, count) == (0, 1, 9)
    assert len(group) == 6 + count * 14
    frame_results = []
    for index in range(count):
        w, h, colors, zero, planes, bits, length, image_id = struct.unpack_from('<BBBBHHIH', group, 6 + index * 14)
        width, height = w or 256, h or 256
        actual = icons[(image_id, group_path[2])]
        expected = source[index]
        assert (width, height, planes, bits, length) == (
            expected['width'], expected['height'], expected['planes'], expected['bits'], expected['length'])
        assert actual == expected['payload']
        frame_results.append(dict(width=width, height=height, bits=bits, native_id=image_id,
                                  bytes=len(actual), sha256=sha(actual), matches_source=True))
    manifests = [blob for parts, blob in leaves if parts[0] == 24]
    assert len(manifests) == 1
    manifest = ET.fromstring(manifests[0].rstrip(b'\0'))
    level = manifest.find('.//{urn:schemas-microsoft-com:asm.v3}requestedExecutionLevel')
    assert level is not None and level.get('level') == expected_level and level.get('uiAccess') == 'false'
    versions = [blob for parts, blob in leaves if parts[0] == 16]
    assert len(versions) == 1
    signature = struct.pack('<I', 0xFEEF04BD)
    fixed = versions[0].find(signature)
    assert fixed >= 0
    values = struct.unpack_from('<13I', versions[0], fixed)
    file_version = (values[2] >> 16, values[2] & 65535, values[3] >> 16, values[3] & 65535)
    assert file_version == (0, 3, 12, 4)
    assert manifest.find('{urn:schemas-microsoft-com:asm.v1}assemblyIdentity').get('version') == '0.3.12.4'
    clr_rva, clr_size = struct.unpack_from('<II', data, directory + 14 * 8)
    clr = file_offset(clr_rva, clr_size)
    if with_managed_icon:
        resource_rva_managed, resource_size_managed = struct.unpack_from('<II', data, clr + 24)
        managed = file_offset(resource_rva_managed, resource_size_managed)
        managed_length = struct.unpack_from('<I', data, managed)[0]
        assert data[managed + 4:managed + 4 + managed_length] == Path(sys.argv[1]).read_bytes()
    assert b'v4.0.30319' in data  # Framework csc emits the CLR version without an SDK target attribute
    assert struct.unpack_from('<H', data, optional + 68)[0] == 2
    return dict(path=path.name, bytes=len(data), sha256=sha(data), machine='AMD64',
                file_version='.'.join(map(str, file_version)), clr='v4.0.30319',
                execution_level=expected_level, managed_icon_matches_source=True if with_managed_icon else None,
                native_group_count=len(groups), native_icon_count=len(icons),
                group_path=group_path, frames=frame_results, status='PASS')


if __name__ == '__main__':
    source = source_icons(Path(sys.argv[1]))
    result = {
        'status': 'PASS',
        'assemblies': [
            inspect_pe(Path(sys.argv[2]), source, 'requireAdministrator', True),
            inspect_pe(Path(sys.argv[3]), source, 'asInvoker', False),
        ],
    }
    Path(sys.argv[4]).write_text(json.dumps(result, indent=2) + '\n', encoding='utf-8')
    for r in result['assemblies']:
        print(r['path'] + ': v' + r['file_version'] + ' x64, native icon frames ' + str(r['native_icon_count']) + ', ' + r['execution_level'])
