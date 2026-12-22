#!/usr/bin/env python3
"""Write Snyk findings to the GitHub Actions job summary."""

from __future__ import annotations

import json
import os
import sys
from typing import Any


SEVERITY_ORDER = {"critical": 0, "high": 1, "medium": 2, "low": 3}


def md_cell(value: Any) -> str:
    text = "" if value is None else str(value)
    return text.replace("|", "\\|").replace("\n", " ").strip()


def as_results(payload: Any) -> list[dict[str, Any]]:
    if isinstance(payload, list):
        return [item for item in payload if isinstance(item, dict)]
    if isinstance(payload, dict):
        return [payload]
    raise ValueError("Snyk JSON must be an object or an array of objects")


def oss_file_resource(result: dict[str, Any], vuln: dict[str, Any]) -> str:
    target = (
        result.get("displayTargetFile")
        or result.get("targetFile")
        or result.get("projectName")
        or result.get("path")
        or ""
    )
    package = vuln.get("packageName") or vuln.get("name") or ""
    version = vuln.get("version") or ""
    package_ref = f"{package}@{version}" if package and version else package or version
    from_path = " > ".join(str(part) for part in (vuln.get("from") or []) if part)
    parts = [part for part in (target, package_ref, from_path) if part]
    return " / ".join(parts)


def iac_file_resource(result: dict[str, Any], issue: dict[str, Any]) -> str:
    file_path = (
        issue.get("file")
        or result.get("targetFile")
        or result.get("displayTargetFile")
        or ""
    )
    resource = issue.get("resource") or issue.get("msg") or ""
    if not resource and issue.get("path"):
        path = issue["path"]
        resource = " > ".join(str(part) for part in path) if isinstance(path, list) else str(path)
    parts = [part for part in (file_path, resource) if part]
    return " / ".join(parts)


def collect_oss_findings(results: list[dict[str, Any]]) -> list[tuple[str, str, str, str]]:
    findings: list[tuple[str, str, str, str]] = []
    for result in results:
        for vuln in result.get("vulnerabilities") or []:
            if not isinstance(vuln, dict):
                continue
            findings.append(
                (
                    str(vuln.get("severity") or ""),
                    str(vuln.get("id") or ""),
                    str(vuln.get("title") or ""),
                    oss_file_resource(result, vuln),
                )
            )
    return findings


def collect_iac_findings(results: list[dict[str, Any]]) -> list[tuple[str, str, str, str]]:
    findings: list[tuple[str, str, str, str]] = []
    for result in results:
        for issue in result.get("infrastructureAsCodeIssues") or []:
            if not isinstance(issue, dict):
                continue
            findings.append(
                (
                    str(issue.get("severity") or ""),
                    str(issue.get("id") or issue.get("publicId") or ""),
                    str(issue.get("title") or issue.get("issue") or ""),
                    iac_file_resource(result, issue),
                )
            )
    return findings


def write_summary(kind: str, payload: Any) -> None:
    summary_path = os.environ.get("GITHUB_STEP_SUMMARY")
    if not summary_path:
        raise RuntimeError("GITHUB_STEP_SUMMARY is not set")

    results = as_results(payload)
    errors = [str(result.get("error")) for result in results if result.get("error")]

    lines: list[str] = []
    if kind == "open-source":
        lines.append("## Snyk Open Source report-only (`--severity-threshold=low`)")
        lines.append("")
        project_count = len(results)
        dependency_total = sum(int(result.get("dependencyCount") or 0) for result in results)
        lines.append(f"- Projects tested: **{project_count}**")
        lines.append(
            f"- NuGet dependencies tested (sum of per-project `dependencyCount`): **{dependency_total}**"
        )
        for result in results:
            name = (
                result.get("displayTargetFile")
                or result.get("targetFile")
                or result.get("projectName")
                or result.get("path")
                or "(unknown project)"
            )
            count = int(result.get("dependencyCount") or 0)
            lines.append(f"  - `{md_cell(name)}`: {count} dependencies")
        findings = collect_oss_findings(results)
    elif kind == "iac":
        lines.append("## Snyk IaC report-only (`--severity-threshold=low`)")
        lines.append("")
        files = []
        for result in results:
            target = result.get("targetFile") or result.get("displayTargetFile") or result.get("path")
            if target:
                files.append(str(target))
        unique_files = sorted(set(files))
        lines.append(f"- ARM JSON files scanned: **{len(unique_files)}**")
        for file_path in unique_files:
            lines.append(f"  - `{md_cell(file_path)}`")
        findings = collect_iac_findings(results)
    else:
        raise ValueError(f"Unknown scan kind: {kind}")

    if errors:
        lines.append("")
        lines.append("Scan errors:")
        for error in errors:
            lines.append(f"- {md_cell(error)}")

    lines.append("")
    findings.sort(key=lambda row: (SEVERITY_ORDER.get(row[0].lower(), 99), row[1], row[3]))
    lines.append(f"Findings: **{len(findings)}**")
    lines.append("")
    if findings:
        lines.append("| Severity | Rule id | Title | File/resource |")
        lines.append("|---|---|---|---|")
        for severity, rule_id, title, file_resource in findings:
            lines.append(
                f"| {md_cell(severity)} | {md_cell(rule_id)} | {md_cell(title)} | {md_cell(file_resource)} |"
            )
    else:
        lines.append("No findings at low severity or above.")

    lines.append("")
    with open(summary_path, "a", encoding="utf-8") as handle:
        handle.write("\n".join(lines) + "\n")


def main() -> int:
    if len(sys.argv) != 3:
        print("Usage: write-snyk-job-summary.py <open-source|iac> <json-file>", file=sys.stderr)
        return 2

    kind = sys.argv[1]
    json_path = sys.argv[2]
    if not os.path.isfile(json_path) or os.path.getsize(json_path) == 0:
        print(f"Snyk JSON output is missing or empty: {json_path}", file=sys.stderr)
        return 1

    with open(json_path, encoding="utf-8") as handle:
        payload = json.load(handle)

    write_summary(kind, payload)
    return 0


if __name__ == "__main__":
    sys.exit(main())
