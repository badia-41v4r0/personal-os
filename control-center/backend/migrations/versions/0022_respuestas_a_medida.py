"""Respuestas a las preguntas típicas de cada oferta, junto al CV y la carta a medida (para solicitudes a mano).

Revision ID: 0022
Revises: 0021
"""
import sqlalchemy as sa
from alembic import op

revision = "0022"
down_revision = "0021"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.add_column("tailored_docs", sa.Column("answers", sa.JSON(), nullable=False, server_default="[]"))


def downgrade() -> None:
    op.drop_column("tailored_docs", "answers")
