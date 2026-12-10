# Changelog

## [0.3.0] - 2026-12-10

### Added

- Literal (`- |`) and folded (`- >`) block scalars as sequence entries.

## [0.2.1] - 2026-12-08

### Added

- Scalar codecs for serializer and deserializer instances.

## [0.1.2] - 2026-11-07

### Added

- Deserialization of `Nullable<T>` from sequence and map nodes.

## [0.1.1] - 2026-10-31

### Added

- `[Serialize]` opts non-public fields and properties into serialization.
- Deserialization into generic collections compatible with `ICollection<>`
  and `IDictionary<,>`.

### Fixed

- `ISet<>` targets now deserialize into `HashSet<>` instead of throwing.
- Flow-style decisions now count entries of generic maps too.

## [0.1.0] - 2026-10-21

### Added

- Initial release.
