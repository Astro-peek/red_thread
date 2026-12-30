from __future__ import annotations

from dataclasses import dataclass

from ._validation import require_id_tuple, require_string


@dataclass(frozen=True, slots=True)
class SuspectState:
    suspect_id: str
    discovered_clue_ids: tuple[str, ...] = ()
    revealed_fact_ids: tuple[str, ...] = ()
    reaction_marker_ids: tuple[str, ...] = ()
    interrogation_count: int = 0
    is_available: bool = True
    schema_version: str = "1.0"

    def to_dict(self) -> dict:
        return {
            "suspect_id": self.suspect_id,
            "discovered_clue_ids": list(self.discovered_clue_ids),
            "revealed_fact_ids": list(self.revealed_fact_ids),
            "reaction_marker_ids": list(self.reaction_marker_ids),
            "interrogation_count": self.interrogation_count,
            "is_available": self.is_available,
            "schema_version": self.schema_version,
        }


    @classmethod
    def from_dict(cls, data: dict) -> SuspectState:
        return cls(
            suspect_id=data["suspect_id"],
            discovered_clue_ids=tuple(data.get("discovered_clue_ids", [])),
            revealed_fact_ids=tuple(data.get("revealed_fact_ids", [])),
            reaction_marker_ids=tuple(data.get("reaction_marker_ids", [])),
            interrogation_count=data.get("interrogation_count", 0),
            is_available=data.get("is_available", True),
            schema_version=data.get("schema_version", "1.0"),
        )

    def __post_init__(self) -> None:
        require_string("suspect_id", self.suspect_id)
        require_string("schema_version", self.schema_version)

        for name in (
            "discovered_clue_ids",
            "revealed_fact_ids",
            "reaction_marker_ids",
        ):
            require_id_tuple(name, getattr(self, name))

        if isinstance(self.interrogation_count, bool) or not isinstance(
            self.interrogation_count, int
        ):
            raise TypeError("'interrogation_count' must be an int.")

        if self.interrogation_count < 0:
            raise ValueError("'interrogation_count' cannot be negative.")

        if not isinstance(self.is_available, bool):
            raise TypeError("'is_available' must be a bool.")