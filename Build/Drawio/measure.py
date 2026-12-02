import math
import re
import struct
import xml.etree.ElementTree as ET
import zlib


def read_svg(path):
    root = ET.parse(path).getroot()
    if local_name(root) != "svg":
        raise ValueError(f"{path.name} is not an SVG preview.")
    return root


def drawn_elements(element):
    kind = local_name(element)
    if kind in ("defs", "metadata", "symbol", "clipPath", "mask", "pattern"):
        return
    if element.get("display") == "none" or element.get("visibility") in ("hidden", "collapse"):
        return
    yield element
    for child in element:
        yield from drawn_elements(child)


def caption_text(root):
    parts = []
    labels = {}
    for element in drawn_elements(root):
        source_id = element.get("data-cfx-source-id")
        if source_id and element.get("data-cfx-role") in ("topology-node-label", "topology-edge-label"):
            lines = labels.setdefault(source_id, [])
            lines.extend(label_ink(child) for child in drawn_elements(element))
        else:
            parts.append(label_ink(element))
    parts.extend(" ".join(filter(None, lines)) for lines in labels.values())
    return [" ".join(part.split()) for part in parts if part and part.strip()]


def label_ink(element):
    if local_name(element) in ("text", "foreignObject"):
        return "".join(element.itertext())
    line = element.get("data-cfx-ink-line")
    if line and any(local_name(child) in ("use", "path") for child in element):
        return line
    return None


def local_name(element):
    return element.tag.rsplit("}", 1)[-1]


NUMBER = r"[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?"


def connector_paths(root, color):
    lines = []
    heads = 0
    for element in drawn_elements(root):
        if local_name(element) != "path" or element.get("stroke", "").upper() != color:
            continue
        data = element.get("d", "")
        if element.get("fill", "").upper() == color and data.rstrip().endswith(("Z", "z")):
            heads += 1
        if element.get("fill", "").lower() != "none":
            continue
        points = re.findall(rf"([ML])\s*({NUMBER})[\s,]+({NUMBER})", data)
        if len(points) < 2 or re.sub(rf"[ML]\s*{NUMBER}[\s,]+{NUMBER}\s*", "", data).strip():
            raise ValueError(f"Expected an M/L connector path for {color}: {data}")
        lines.append([(float(x), float(y)) for _, x, y in points])
    return lines, heads


def relative_path(path, origin):
    return [(round(x - origin[0], 3), round(y - origin[1], 3)) for x, y in path]


def terminal_delta(reference, actual):
    dx = reference[-1][0] - reference[-2][0]
    dy = reference[-1][1] - reference[-2][1]
    length = math.hypot(dx, dy)
    if not length:
        raise ValueError("Desktop connector ends with a zero-length segment.")
    x = actual[-1][0] - reference[-1][0]
    y = actual[-1][1] - reference[-1][1]
    return abs((x * dx + y * dy) / length), abs((x * dy - y * dx) / length)


def compare_routes(page, desktop, chartforgex, swatches, errors):
    observations = []
    for route in page.get("routes", []):
        color = route["color"].upper()
        ref_lines, ref_heads = connector_paths(desktop, color)
        actual_lines, actual_heads = connector_paths(chartforgex, color)
        expected = route.get("count", 1)
        observed = {"color": color, "desktop": ref_lines, "chartforgex": actual_lines,
                    "desktopArrowheads": ref_heads, "chartforgexArrowheads": actual_heads}
        observations.append(observed)
        if len(ref_lines) != expected or len(actual_lines) != expected:
            errors.append(f"{color} should paint {expected} connector paths. Desktop {len(ref_lines)}, ChartForgeX {len(actual_lines)}.")
            continue
        if ref_heads != expected or actual_heads != expected:
            errors.append(f"{color} should paint {expected} arrowheads. Desktop {ref_heads}, ChartForgeX {actual_heads}.")
        ref_origin = ref_lines[0][0]
        actual_origin = actual_lines[0][0]
        anchor = next(iter(swatches.values()), None)
        if anchor and anchor["desktop"] and anchor["chartforgex"]:
            ref_start = relative_path([ref_origin], anchor["desktop"])[0]
            actual_start = relative_path([actual_origin], anchor["chartforgex"])[0]
            observed["desktopAnchoredStart"] = ref_start
            observed["chartforgexAnchoredStart"] = actual_start
            if max(abs(a - b) for a, b in zip(ref_start, actual_start)) > 4:
                errors.append(f"{color} connector start shifted relative to the shape. Desktop {ref_start}, ChartForgeX {actual_start}.")
        for ref_line, actual_line in zip(ref_lines, actual_lines):
            ref_path = relative_path(ref_line, ref_origin)
            actual_path = relative_path(actual_line, actual_origin)
            if len(ref_path) != len(actual_path):
                errors.append(f"{color} route has different bends. Desktop {ref_path}, ChartForgeX {actual_path}.")
                continue
            # The two engines stop line ink at different points under the arrowhead.
            along, across = terminal_delta(ref_path, actual_path)
            if along > 13 or across > 1 or any(
                max(abs(a - b) for a, b in zip(ref_point, actual_point)) > 1
                for ref_point, actual_point in zip(ref_path[:-1], actual_path[:-1])
            ):
                errors.append(f"{color} route departs from Desktop. Desktop {ref_path}, ChartForgeX {actual_path}.")
    return observations


def paeth(left, above, diagonal):
    candidate = left + above - diagonal
    left_error = abs(candidate - left)
    above_error = abs(candidate - above)
    diagonal_error = abs(candidate - diagonal)
    if left_error <= above_error and left_error <= diagonal_error:
        return left
    return above if above_error <= diagonal_error else diagonal


def read_png(path):
    image = path.read_bytes()
    if len(image) < 33 or not image.startswith(b"\x89PNG\r\n\x1a\n") or image[12:16] != b"IHDR":
        raise ValueError(f"{path.name} is not a PNG preview.")
    width, height, depth, mode, compression, filtering, interlace = struct.unpack_from(">IIBBBBB", image, 16)
    if (depth, compression, filtering, interlace) != (8, 0, 0, 0) or mode not in (2, 6):
        raise ValueError(f"Expected a non-interlaced RGB or RGBA preview: {path.name}")
    if width < 1 or height < 1 or width * height > 4_000_000:
        raise ValueError(f"Unexpected preview dimensions in {path.name}: {width} x {height}")

    segments = []
    offset = 8
    while offset + 12 <= len(image):
        length, chunk = struct.unpack_from(">I4s", image, offset)
        end = offset + 12 + length
        if end > len(image):
            raise ValueError(f"Truncated {chunk!r} in {path.name}")
        if chunk == b"IDAT":
            segments.append(image[offset + 8:end - 4])
        if chunk == b"IEND":
            break
        offset = end

    channels = 3 if mode == 2 else 4
    stride = width * channels
    expected = (stride + 1) * height
    decoder = zlib.decompressobj()
    try:
        scanlines = decoder.decompress(b"".join(segments), expected + 1)
    except zlib.error as error:
        raise ValueError(f"Invalid compressed raster in {path.name}.") from error
    if not decoder.eof or len(scanlines) != expected:
        raise ValueError(f"Wrong decoded raster length in {path.name}")
    rows = []
    above = bytes(stride)
    for offset in range(0, expected, stride + 1):
        kind = scanlines[offset]
        row = bytearray(scanlines[offset + 1:offset + 1 + stride])
        if kind > 4:
            raise ValueError(f"Unsupported PNG row filter {kind} in {path.name}")
        if kind:
            for index in range(stride):
                left = row[index - channels] if index >= channels else 0
                up = above[index]
                if kind == 1:
                    prediction = left
                elif kind == 2:
                    prediction = up
                elif kind == 3:
                    prediction = (left + up) // 2
                else:
                    diagonal = above[index - channels] if index >= channels else 0
                    prediction = paeth(left, up, diagonal)
                row[index] = (row[index] + prediction) & 255
        rows.append(row)
        above = row
    return (width, height, channels, rows)


def color_points(png, swatches):
    width, _, channels, rows = png
    points = {}
    tolerances = []
    for swatch in swatches:
        color = swatch["color"]
        if not re.fullmatch(r"#[a-fA-F0-9]{6}", color):
            raise ValueError(f"Expected a 24-bit swatch color, got {color}")
        rgb = bytes.fromhex(color[1:])
        if rgb in points:
            raise ValueError(f"Duplicate swatch color {color}")
        points[rgb] = []
        if swatch.get("colorTolerance", 8):
            tolerances.append((rgb, swatch.get("colorTolerance", 8)))
    nearest = {rgb: rgb for rgb in points}
    for y, row in enumerate(rows):
        for x in range(width):
            index = x * channels
            if channels == 4 and row[index + 3] < 250:
                continue
            pixel = bytes(row[index:index + 3])
            if pixel not in nearest:
                nearest[pixel] = nearest_color(pixel, tolerances)
            match = nearest[pixel]
            if match is not None:
                points[match].append((x, y))
    return {"#" + rgb.hex().upper(): area for rgb, area in points.items()}


def nearest_color(pixel, tolerances):
    closest = None
    smallest = 256
    for rgb, tolerance in tolerances:
        distance = max(abs(a - b) for a, b in zip(pixel, rgb))
        if distance <= tolerance and distance < smallest:
            closest = rgb
            smallest = distance
    return closest


def bounds(points):
    if not points:
        return None
    xs, ys = zip(*points)
    return (min(xs), min(ys), max(xs) + 1, max(ys) + 1)


def largest_component(points):
    remaining = set(points)
    largest = []
    while remaining:
        seed = remaining.pop()
        connected = [seed]
        for x, y in connected:
            for neighbor in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                if neighbor in remaining:
                    remaining.remove(neighbor)
                    connected.append(neighbor)
        if len(connected) > len(largest):
            largest = connected
    return largest


def relative_box(box, anchor):
    return (
        box[0] - anchor[0],
        box[1] - anchor[1],
        box[2] - box[0],
        box[3] - box[1],
    )


def sample_swatch(points, anchor, sample):
    x = anchor[0] + sample["x"]
    y = anchor[1] + sample["y"]
    radius = sample.get("radius", 2)
    return any(abs(px - x) <= radius and abs(py - y) <= radius for px, py in points)


def compare_swatches(page, desktop, chartforgex, errors):
    swatches = page.get("swatches", [])
    if not swatches:
        return {}
    colors = [swatch["color"].upper() for swatch in swatches]
    reference = color_points(desktop, swatches)
    actual = color_points(chartforgex, swatches)
    for color, swatch in zip(colors, swatches):
        if not swatch.get("disconnected", False):
            reference[color] = largest_component(reference[color])
            actual[color] = largest_component(actual[color])
    anchor_ref = bounds(reference[colors[0]])
    anchor_actual = bounds(actual[colors[0]])
    measurements = {}
    for color, swatch in zip(colors, swatches):
        ref_bounds = bounds(reference[color])
        actual_bounds = bounds(actual[color])
        observation = {
            "desktop": ref_bounds,
            "chartforgex": actual_bounds,
            "desktopPixels": len(reference[color]),
            "chartforgexPixels": len(actual[color]),
        }
        measurements[color] = observation
        if ref_bounds is None or actual_bounds is None:
            missing = "Desktop" if ref_bounds is None else "ChartForgeX"
            errors.append(f"{missing} preview has no visible {color} pixels.")
        if ref_bounds and actual_bounds and anchor_ref and anchor_actual:
            ref_box = relative_box(ref_bounds, anchor_ref)
            actual_box = relative_box(actual_bounds, anchor_actual)
            difference = [abs(a - b) for a, b in zip(ref_box, actual_box)]
            observation["relativeDifference"] = difference
            size_tolerance = swatch.get("tolerance", 3)
            position_tolerance = swatch.get("positionTolerance", size_tolerance)
            if max(difference[:2]) > position_tolerance or max(difference[2:]) > size_tolerance:
                errors.append(f"{color} bounds differ: Desktop {ref_box}, ChartForgeX {actual_box}.")
        if anchor_ref is None or anchor_actual is None:
            continue
        for sample in swatch.get("samples", []):
            observed_ref = sample_swatch(reference[color], anchor_ref, sample)
            observed_actual = sample_swatch(actual[color], anchor_actual, sample)
            expected = sample.get("present", True)
            if observed_ref != expected or observed_actual != expected:
                errors.append(
                    f"{color} at ({sample['x']}, {sample['y']}) expected {expected}; "
                    f"Desktop {observed_ref}, ChartForgeX {observed_actual}."
                )
    return measurements
