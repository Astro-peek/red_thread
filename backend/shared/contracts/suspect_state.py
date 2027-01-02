from __future__ import annotations

from dataclasses import dataclass

from ._validation import require_id_tuple, require_string


def _validate_id_collection(name: str, value: object) -> tuple[str, ...]:
    if not isinstance(value, (list, tuple)):
        raise TypeError(f"'{name}' must be a list or tuple.")

    return tuple(value)


@dataclass(frozen=True, slots=True)
class SuspectState:
    suspect_id: str
    discovered_clue_ids: tuple[str, ...] = ()
    revealed_fact_ids: tuple[str, ...] = ()
    interrogation_count: int = 0
    schema_version: str = "1.0"

    def __post_init__(self) -> None:
        require_string("suspect_id", self.suspect_id)
        require_string("schema_version", self.schema_version)

        for name in ("discovered_clue_ids", "revealed_fact_ids"):
            require_id_tuple(name, getattr(self, name))

        if isinstance(self.interrogation_count, bool) or not isinstance(
            self.interrogation_count, int
        ):
            raise TypeError("'interrogation_count' must be an int.")

        if self.interrogation_count < 0:
            raise ValueError("'interrogation_count' cannot be negative.")

    def to_dict(self) -> dict:
        return {
            "suspect_id": self.suspect_id,
            "discovered_clue_ids": list(self.discovered_clue_ids),
            "revealed_fact_ids": list(self.revealed_fact_ids),
            "interrogation_count": self.interrogation_count,
            "schema_version": self.schema_version,
        }

    @classmethod
    def from_dict(cls, data: dict) -> SuspectState:
        if not isinstance(data, dict):
            raise TypeError("'data' must be a dictionary.")

        return cls(
            suspect_id=data["suspect_id"],
            discovered_clue_ids=_validate_id_collection(
                "discovered_clue_ids",
                data.get("discovered_clue_ids", []),
            ),
            revealed_fact_ids=_validate_id_collection(
                "revealed_fact_ids",
                data.get("revealed_fact_ids", []),
            ),
            interrogation_count=data.get("interrogation_count", 0),
            schema_version=data.get("schema_version", "1.0"),
        )
