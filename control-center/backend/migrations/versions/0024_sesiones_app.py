"""Sesiones de las apps nativas: tipo de sesión, nombre del dispositivo y plataforma.

Revision ID: 0024
Revises: 0023
"""
import sqlalchemy as sa
from alembic import op

revision = "0024"
down_revision = "0023"
branch_labels = None
depends_on = None


def upgrade() -> None:
    with op.batch_alter_table("auth_sessions") as b:
        b.add_column(sa.Column("kind", sa.String(16), nullable=False, server_default="navegador"))
        b.add_column(sa.Column("device_name", sa.String(80), nullable=False, server_default=""))
        b.add_column(sa.Column("platform", sa.String(16), nullable=False, server_default=""))


def downgrade() -> None:
    with op.batch_alter_table("auth_sessions") as b:
        b.drop_column("platform")
        b.drop_column("device_name")
        b.drop_column("kind")
