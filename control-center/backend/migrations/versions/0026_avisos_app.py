"""Avisos: que al tocarlos se abra la app nativa en vez del panel.

Revision ID: 0026
Revises: 0025
"""
import sqlalchemy as sa
from alembic import op

revision = "0026"
down_revision = "0025"
branch_labels = None
depends_on = None


def upgrade() -> None:
    with op.batch_alter_table("push_subscriptions") as b:
        b.add_column(sa.Column("abrir_app", sa.Boolean(), nullable=False, server_default=sa.false()))


def downgrade() -> None:
    with op.batch_alter_table("push_subscriptions") as b:
        b.drop_column("abrir_app")
