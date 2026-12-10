"""La pasarela del agente de solicitudes con cuentas: Docker simulado, el resto de verdad."""
import asyncio
import importlib
import json
import subprocess
import sys
from pathlib import Path

import pytest

VID = "12345678-1234-1234-1234-1234567890ab"
CAMPOS = [{"ref": "f1", "tipo": "email", "etiqueta": "Email", "valor": ""},
          {"ref": "f2", "tipo": "password", "etiqueta": "Password", "valor": ""},
          {"ref": "f3", "tipo": "password", "etiqueta": "Verify Password", "valor": ""}]
BOTONES = [{"ref": "b1", "texto": "Create Account", "tipo": "button"}, {"ref": "b2", "texto": "Submit", "tipo": "submit"}]


@pytest.fixture()
def ha(tmp_path, monkeypatch):
    monkeypatch.setenv("CC_HOSTAGENT_TOKEN", "t" * 40)
    monkeypatch.setenv("CC_DATA_DIR", str(tmp_path))
    monkeypatch.setenv("POS_SECRETS_DIR", str(tmp_path / "secrets"))
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    import hostagent
    importlib.reload(hostagent)
    ordenes = []

    def docker(*args, timeout=30, input=None):
        ordenes.append((args, input))
        if args[0] == "inspect":
            return subprocess.CompletedProcess(args, 0, b"solicitud|aplicaciones" if "Labels" in " ".join(args) else b"running", b"")
        op = args[args.index("-c") + 2] if "-c" in args else ""
        if op == "fields":
            out = {"url": "https://acme.wd3.myworkdayjobs.com/es/login", "titulo": "Crear cuenta", "campos": CAMPOS,
                   "botones": BOTONES, "bloqueos": ["inicio de sesión"]}
        elif op == "fill":
            out = {"rellenados": list(json.loads(input)["valores"]), "errores": [], "campos": CAMPOS}
        elif op == "click":
            out = {"pulsado": "Create Account", "campos": []}
        else:
            out = {}
        return subprocess.CompletedProcess(args, 0, json.dumps(out).encode(), b"")
    monkeypatch.setattr(hostagent.vms, "docker", docker)
    return hostagent, ordenes


def pasarela(ha_mod, tmp_path, cfg, llamadas):
    async def main():
        srv = await ha_mod.start_gateway("ses", cfg, tmp_path, asyncio.Queue())
        out = []
        for op, args in llamadas:
            r, w = await asyncio.open_unix_connection(str(tmp_path / "vc.sock"))
            w.write((json.dumps({"op": op, "args": args}) + "\n").encode())
            await w.drain()
            out.append(json.loads(await r.readline()))
            w.close()
        srv.close()
        return out
    return asyncio.run(main())


CFG = {"profile": "aplicaciones", "vc_id": VID, "owner": "solicitud", "docs": []}


def test_crea_la_cuenta_sin_que_el_agente_vea_la_contrasena(ha, tmp_path):
    mod, ordenes = ha
    r, clic, enviar = pasarela(mod, tmp_path, CFG | {"cuentas": {"email": "ana@prueba.es"}}, [
        ("form_credentials", {"email": "f1", "password": ["f2", "f3"]}),
        ("form_click", {"ref": "b1"}),
        ("form_click", {"ref": "b2"}),
    ])
    pw = mod.PORTALES.revelar("acme.wd3.myworkdayjobs.com")["password"]
    assert r["cuenta"] == "nueva" and r["portal"] == "acme.wd3.myworkdayjobs.com" and pw not in json.dumps(r)
    relleno = next((a, i) for a, i in ordenes if "fill" in a)
    assert pw not in " ".join(relleno[0]) and json.loads(relleno[1])["valores"] == {"f2": pw, "f3": pw, "f1": "ana@prueba.es"}
    assert clic["pulsado"] == "Create Account"
    assert "error" in enviar and not any("click" in a and "Submit" in json.dumps(a) for a, _ in ordenes)


def test_sin_permiso_no_hay_cuentas_ni_entrar(ha, tmp_path):
    mod, _ = ha
    r, clic = pasarela(mod, tmp_path, CFG, [("form_credentials", {"email": "f1", "password": ["f2"]}), ("form_click", {"ref": "b1"})])
    assert "no ha permitido" in r["error"] and "no ha permitido" in clic["error"] and mod.PORTALES.lista() == []


def test_la_contrasena_no_va_a_un_campo_visible(ha, tmp_path):
    mod, _ = ha
    (r,) = pasarela(mod, tmp_path, CFG | {"cuentas": {"email": "ana@prueba.es"}}, [("form_credentials", {"password": ["f1"]})])
    assert "no es un campo de contraseña" in r["error"] and mod.PORTALES.lista() == []
