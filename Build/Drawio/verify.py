import hashlib
import json
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

from measure import caption_text, compare_routes, compare_swatches, read_png, read_svg


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def canonical(path):
    root = ET.parse(path).getroot()
    if root.tag == "mxfile":
        if len(root) == 0 or any(
            page.tag != "diagram" or page.find("mxGraphModel") is None for page in root
        ):
            raise ValueError(f"{path.name} did not return plain page models.")
    elif root.tag != "mxGraphModel":
        raise ValueError(f"{path.name} did not return a native draw.io document.")
    return ET.canonicalize(ET.tostring(root, encoding="unicode"))


def page_inventory(source):
    root = ET.fromstring(source)
    def cell_count(model):
        cells = model.find("root")
        if cells is None:
            raise ValueError("Desktop reference is missing the model root.")
        return len(cells)
    if root.tag == "mxGraphModel":
        return [{"cells": cell_count(root)}]
    return [
        {"id": page.get("id"), "name": page.get("name"), "cells": cell_count(page.find("mxGraphModel"))}
        for page in root
    ]


def ignore_compression_form(source):
    root = ET.fromstring(source)
    if root.tag == "mxfile":
        root.attrib.pop("compressed", None)
    return ET.canonicalize(ET.tostring(root, encoding="unicode"))


def verify_xml(directory, case, errors):
    reference = canonical(directory / "reference.xml")
    (directory / "canonical-reference.xml").write_text(reference, encoding="utf-8")
    inventory = page_inventory(reference)
    expected = case.get("expectedPages", [])
    if expected and (len(inventory) != len(expected) or any(
        any(page.get(key) != contract[key] for key in ("id", "name", "cells") if key in contract)
        for page, contract in zip(inventory, expected)
    )):
        errors.append(f"Desktop reference page/cell inventory differs from the original: {inventory}")
    comparisons = {}
    def compare(name, expected_xml, ignore_compression=False):
        try:
            reopened = canonical(directory / f"{name}.xml")
            expected = ignore_compression_form(expected_xml) if ignore_compression else expected_xml
            actual = ignore_compression_form(reopened) if ignore_compression else reopened
            comparisons[name] = actual == expected
            if actual != expected:
                errors.append(f"{name} produced different native XML.")
                (directory / f"canonical-{name}.xml").write_text(reopened, encoding="utf-8")
            return reopened
        except (OSError, ValueError, ET.ParseError) as error:
            comparisons[name] = False
            errors.append(str(error))
            return None

    for extension in ("native", "svg", "png"):
        compare(f"reopened-{extension}", reference)
    for source in case["inputs"]:
        number = source["number"]
        alternative = compare(f"input-{number}-reference", reference, ignore_compression=True)
        if alternative is not None:
            compare(f"input-{number}-reopened", alternative)
    return {
        "referenceSha256": hashlib.sha256(reference.encode("utf-8")).hexdigest(),
        "pages": inventory,
        "comparisons": comparisons,
    }


def verify_page(directory, page, preview_page, errors):
    number = page["number"]
    reference = directory / f"desktop-{number}"
    if number == preview_page:
        actual = directory / "editable"
        actual_svg = actual.with_suffix(".drawio.svg")
        actual_png = actual.with_suffix(".drawio.png")
    else:
        actual = directory / f"chartforgex-{number}"
        actual_svg = actual.with_suffix(".svg")
        actual_png = actual.with_suffix(".png")

    ref_svg = read_svg(reference.with_suffix(".svg"))
    product_svg = read_svg(actual_svg)
    ref_labels = caption_text(ref_svg)
    actual_labels = caption_text(product_svg)
    for side, labels in (("Desktop", ref_labels), ("ChartForgeX", actual_labels)):
        for expected in page.get("labels", []):
            if not any(expected in label for label in labels):
                errors.append(f"{side} did not draw SVG caption {expected!r}.")
        for hidden in page.get("absentLabels", []):
            if any(hidden in label for label in labels):
                errors.append(f"{side} drew hidden SVG caption {hidden!r}.")

    ref_png = read_png(reference.with_suffix(".png"))
    product_png = read_png(actual_png)
    swatches = compare_swatches(page, ref_png, product_png, errors)
    return {
        "number": number,
        "editablePreview": number == preview_page,
        "desktop": {"labels": ref_labels, "svgViewBox": ref_svg.get("viewBox"), "pngSize": ref_png[:2]},
        "chartforgex": {"labels": actual_labels, "svgViewBox": product_svg.get("viewBox"), "pngSize": product_png[:2]},
        "swatches": swatches,
        "routes": compare_routes(page, ref_svg, product_svg, swatches, errors),
    }


def verify_case(case):
    directory = Path(case["directory"])
    observed = read_json(directory / "chartforgex.json")
    errors = observed["Errors"] + read_json(directory / "desktop-errors.json")
    result = {
        "name": case["name"],
        "source": case["original"],
        "sha256": case["sha256"],
        "provenance": case.get("provenance"),
        "inputs": [{key: value for key, value in item.items() if key != "source"} for item in case["inputs"]],
        "stencilLibraries": [{key: value for key, value in item.items() if key != "source"}
                             for item in case.get("stencilLibraries", [])],
        "chartforgex": observed,
        "pages": [],
        "errors": errors,
    }
    try:
        result["nativeXml"] = verify_xml(directory, case, errors)
    except (OSError, ValueError, ET.ParseError) as error:
        errors.append(str(error))
    for page in case["pages"]:
        page_errors = []
        try:
            result["pages"].append(verify_page(directory, page, observed["PreviewPage"], page_errors))
        except (OSError, ValueError, ET.ParseError) as error:
            page_errors.append(str(error))
        errors.extend(f"Page {page['number']}: {error}" for error in page_errors)
    result["success"] = not errors
    for error in errors:
        print(f"{case['name']}: {error}", file=sys.stderr)
    return result


def main(plan_path):
    plan = read_json(plan_path)
    results = [verify_case(case) for case in plan["cases"]]
    changed = plan.get("producerAfter", plan["producer"]) != plan["producer"]
    receipt = {
        "desktop": plan["desktop"],
        "producer": plan["producer"],
        "sourceStable": not changed,
        "cases": results,
        "success": bool(results) and not changed and all(case["success"] for case in results),
    }
    destination = plan_path.parent / "desktop-conformance.json"
    destination.write_text(json.dumps(receipt, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    passed = sum(case["success"] for case in results)
    print(f"{passed}/{len(results)} draw.io Desktop cases passed. Receipt: {destination}")
    if changed:
        print("The producer changed while the conformance lane was running.", file=sys.stderr)
    return 0 if receipt["success"] else 1


if __name__ == "__main__":
    sys.exit(main(Path(sys.argv[1])))
