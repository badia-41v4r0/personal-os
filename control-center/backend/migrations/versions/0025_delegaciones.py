"""Chat único: encargos de Jarvis a los asistentes de cada apartado.

Revision ID: 0025
Revises: 0024
"""
import sqlalchemy as sa
from alembic import op

revision = "0025"
down_revision = "0024"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.create_table(
        "delegaciones",
        sa.Column("id", sa.String(36), primary_key=True),
        sa.Column("conversacion_id", sa.String(36), sa.ForeignKey("chat_sessions.id", ondelete="CASCADE"), nullable=False),
        sa.Column("run_id", sa.String(36), nullable=False),
        sa.Column("asistente", sa.String(40), nullable=False),
        sa.Column("tarea", sa.Text(), nullable=False, server_default=""),
        sa.Column("estado", sa.String(16), nullable=False, server_default="en_cola"),
        sa.Column("sesion_id", sa.String(36), nullable=False, server_default=""),
        sa.Column("sub_run_id", sa.String(36), nullable=True),
        sa.Column("resultado", sa.Text(), nullable=False, server_default=""),
        sa.Column("contaminada", sa.Boolean(), nullable=False, server_default=sa.false()),
        sa.Column("respuesta_run_id", sa.String(36), nullable=True),
        sa.Column("creada", sa.DateTime(), nullable=False),
        sa.Column("terminada", sa.DateTime(), nullable=True),
    )
    op.create_index("ix_delegaciones_conversacion_id", "delegaciones", ["conversacion_id"])
    op.create_index("ix_delegaciones_run_id", "delegaciones", ["run_id"])
    op.create_index("ix_delegaciones_sub_run_id", "delegaciones", ["sub_run_id"])
    op.create_index("ix_delegaciones_respuesta_run_id", "delegaciones", ["respuesta_run_id"])


def downgrade() -> None:
    op.drop_table("delegaciones")
