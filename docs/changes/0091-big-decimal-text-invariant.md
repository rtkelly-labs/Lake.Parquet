---
title: "BigDecimal's text is the same in every culture"
kind: code
status: fork-only
depends_on: []
evidence: failing-test
---

# 0091 BigDecimal's text is the same in every culture

## What and why

Found by CA1305 in the analyzer evaluation.

- **Problem:** `BigDecimal.ToString()` formatted its parts with the current culture. With a scale, it writes the
  digits itself and prefixes an ASCII `-`. With a scale of zero, it returned `UnscaledValue.ToString()`, whose sign
  is the culture's. So the same kind of value had two signs: on .NET under ICU, Swedish, Norwegian and Finnish
  cultures (`sv-SE`, `nb-NO`, `fi-FI`) give `−123` (U+2212), and Persian (`fa-IR`) gives U+200E then U+2212, where
  `-1.23` keeps its ASCII minus. Text like that does not parse back with the invariant culture, and differs between
  machines.
- **Change:** `UnscaledValue.ToString()` and `fpAbs.ToString()` take `CultureInfo.InvariantCulture`. The text is now
  the invariant culture's in every case: ASCII digits and an ASCII minus.

## Evaluation

- **Test** (`Types/BigDecimalCultureTest`, 3): under a culture whose negative sign is U+2212, `-123` at scale 0,
  `-1.23` at scale 2 and `123` at scale 0 print as `-123`, `-1.23` and `123`.
- **Without the change:** the scale-0 negative case fails (`−123`).
- **Suite:** all pass on net8.0 and net10.0.

## Upstream

Upstream has the same code. A person may propose it from `lake/change/0091-big-decimal-text-invariant`.

## Compatibility

Under a culture with another negative sign, a negative `BigDecimal` with a scale of zero now prints with `-`. Text
in every other case is unchanged.
