"""Cuentas en portales: la contraseña no sale del Host Agent, y el agente solo pulsa botones que avanzan."""
import json
import stat
import string
import sys
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import portales  # noqa: E402
import sesiones  # noqa: E402
import vms  # noqa: E402


def test_la_cuenta_se_crea_una_vez_y_con_permisos_600(tmp_path):
    a = portales.Almacen(tmp_path / "secrets")
    c, nueva = a.cuenta("Acme.wd3.myworkdayjobs.com", "ana@prueba.es")
    assert nueva and c["email"] == "ana@prueba.es" and len(c["password"]) == 20
    assert stat.S_IMODE((tmp_path / "secrets/portales.json").stat().st_mode) == 0o600
    otra, nueva = a.cuenta("acme.wd3.myworkdayjobs.com", "otro@prueba.es")
    assert not nueva and otra["password"] == c["password"] and otra["email"] == "ana@prueba.es"  # la misma cuenta
    # la lista no lleva contraseñas
    assert a.lista() == [{"portal": "acme.wd3.myworkdayjobs.com", "email": "ana@prueba.es", "creada": c["creada"]}]
    assert "password" not in json.dumps(a.lista())
    assert a.revelar("acme.wd3.myworkdayjobs.com")["password"] == c["password"]
    assert a.olvidar("acme.wd3.myworkdayjobs.com") and not a.olvidar("acme.wd3.myworkdayjobs.com") and a.lista() == []


@pytest.mark.parametrize("host", ["", "localhost", "../secrets", "acme.com/x", "a..b.com"])
def test_portal_no_valido(tmp_path, host):
    with pytest.raises(ValueError):
        portales.Almacen(tmp_path).cuenta(host, "ana@prueba.es")


def test_sin_email_valido_no_se_crea(tmp_path):
    with pytest.raises(ValueError):
        portales.Almacen(tmp_path).cuenta("acme.myworkdayjobs.com", "no-es-un-email")


def test_contrasenas_fuertes_y_distintas():
    ps = {portales.generar() for _ in range(50)}
    assert len(ps) == 50
    for p in ps:
        assert any(c in string.ascii_uppercase for c in p) and any(c in string.ascii_lowercase for c in p)
        assert any(c in string.digits for c in p) and any(c in "!#%*+-=?@" for c in p)


RELLENO = [{"ref": "f1", "tipo": "text", "valor": "Ana"}]


@pytest.mark.parametrize("texto,campos,cuentas,vale", [
    ("Next", RELLENO, False, True),
    ("Guardar y continuar", RELLENO, False, True),
    ("Atrás", [], False, True),
    ("Create Account", [], True, True),
    ("Create Account", [], False, False),  # sin permiso del usuario
    ("Iniciar sesión", [], True, True),
    ("Submit", [], True, False),
    ("Enviar solicitud", [], True, False),
    ("Submit application", RELLENO, True, False),
    ("Confirm", [], True, False),
    ("Apply", [], False, True),  # en la página de la oferta, abre el formulario
    ("Apply", RELLENO, False, False),  # con campos rellenados puede ser el envío
    ("", [], True, False),
    ("Comprar", [], True, False),
])
def test_que_botones_puede_pulsar(texto, campos, cuentas, vale):
    assert (portales.puede_pulsar({"ref": "b1", "texto": texto}, campos, cuentas) == "") is vale


def test_la_contrasena_solo_en_campos_de_contrasena():
    campos = [{"ref": "f1", "tipo": "email"}, {"ref": "f2", "tipo": "password"}, {"ref": "f3", "tipo": "password"},
              {"ref": "f4", "tipo": "text"}]
    assert portales.campos_credenciales(campos, "f1", ["f2", "f3"]) == ""
    assert portales.campos_credenciales(campos, None, ["f2"]) == ""
    assert portales.campos_credenciales(campos, "f1", ["f4"])  # un campo visible: no
    assert portales.campos_credenciales(campos, "f2", ["f3"])  # el email en un campo de contraseña: no
    assert portales.campos_credenciales(campos, "f1", [])
    assert portales.campos_credenciales(campos, "f1", ["f2", "f2"])


def test_las_cuentas_solo_con_un_email_valido():
    assert sesiones._cuentas({"email": "ana@prueba.es"}) == {"email": "ana@prueba.es"}
    for malo in (None, {}, {"email": "x"}, {"email": "a@b.c\n--x"}, "ana@prueba.es"):
        assert sesiones._cuentas(malo) is None


def test_el_formulario_oculta_contrasenas_y_las_recibe_por_la_entrada():
    assert "t === 'password' ? (e.value ? '********' : '')" in vms.FORM_PY
    c = vms.form_cmd("fill", {"valores": {"f2": "secreta"}}, stdin=True)
    assert c[-1] == "-" and "secreta" not in " ".join(c)
    assert {"form_click", "form_credentials"} <= vms.APLICACIONES_OPS and "form_submit" not in vms.APLICACIONES_OPS
