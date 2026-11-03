---
title: "Argument exceptions name the argument, and an unencodable max is reported as the max"
kind: code
status: fork-only
depends_on: [0008, 0019]
evidence: failing-test
---

# 0090 Argument exceptions name the argument, and an unencodable max is reported as the max

## What and why

Found by CA2208 in the analyzer evaluation.

- **Problem:**
  - `ReadStreamSubStream`'s constructor and `Read`, and `ReadSpanSubStream.Read`, passed their message as the one
    argument of `ArgumentOutOfRangeException`, whose one-argument constructor takes the parameter's name. `ParamName`
    was the message (`"Invalid offset/count."`), and `Message` read
    `Specified argument was out of the range of valid values. (Parameter 'Invalid offset/count.')`.
  - `DataColumnStatistics.ToThriftStatistics`, when the maximum could not be encoded, reported the minimum:
    `could not encode {MinValue}`, a copy of the line above it. Both throws also named `MinValue`, a property, as the
    parameter.
- **Change:**
  - The three `ArgumentOutOfRangeException`s take `(paramName, message)`: `start` or `length` in the constructor
    (whichever is negative, `start` first), and `offset` when it is negative, else `count`, in `Read`. Messages are
    unchanged.
  - `ToThriftStatistics` throws `ArgumentException($"could not encode {MinValue}")` and
    `ArgumentException($"could not encode {MaxValue}")`, with no parameter name.

## Evaluation

- **Tests:**
  - `Extensions/SubStreamArgumentNamesTest` (3): each substream's `Read`, and `ReadStreamSubStream`'s constructor,
    throw with `ParamName` `offset`, `count`, `start` or `length`, whichever is out of range.
  - `Writer/StatisticsEncodeFailureTest` (2): statistics whose maximum, then whose minimum, cannot be encoded for an
    `INT32` column throw with the message `could not encode` and that value.
- **Without the change:** the three substream tests and both statistics tests fail.
- **Suite:** all pass on net8.0 and net10.0.

## Upstream

Upstream has the same code. A person may propose it from `lake/change/0090-argument-exceptions-name-their-argument`.

## Compatibility

`ParamName` and `Message` of these exceptions change; their types do not. The statistics throws no longer carry a
parameter name.
