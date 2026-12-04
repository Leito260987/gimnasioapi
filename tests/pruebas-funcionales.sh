#!/usr/bin/env bash
# ===========================================================================
#  API GIMNASIO - Pruebas funcionales de extremo a extremo
# ---------------------------------------------------------------------------
#  Recorre la API comprobando, para cada caso, que el codigo HTTP devuelto sea
#  el esperado. Cubre autenticacion, refresco y rotacion de tokens, control de
#  acceso por rol, propiedad de recursos, validaciones, reglas de negocio,
#  transacciones y procedimientos almacenados.
#
#  Uso:
#     bash tests/pruebas-funcionales.sh [URL_BASE]
#
#  Requisitos: la API debe estar en ejecucion y curl disponible.
#  El script es re-ejecutable: los usuarios que crea llevan un sufijo unico.
# ===========================================================================

set -u

BASE="${1:-http://localhost:5058}"
SUFIJO="$(date +%H%M%S)"

TOTAL=0
OK=0
FALLIDAS=0
FALLOS=""

azul()  { printf '\033[1;34m%s\033[0m\n' "$1"; }
verde() { printf '\033[0;32m%s\033[0m\n' "$1"; }
rojo()  { printf '\033[0;31m%s\033[0m\n' "$1"; }

# Cuerpo de la ultima respuesta, para encadenar pruebas.
RESPUESTA=""

# ---------------------------------------------------------------------------
# probar <descripcion> <http_esperado> <metodo> <ruta> [token] [cuerpo_json]
# ---------------------------------------------------------------------------
probar() {
    local descripcion="$1" esperado="$2" metodo="$3" ruta="$4"
    local token="${5:-}" cuerpo="${6:-}"

    TOTAL=$((TOTAL + 1))

    local args=(-s -w '\n%{http_code}' -X "$metodo" "$BASE$ruta")
    [ -n "$token" ]  && args+=(-H "Authorization: Bearer $token")
    if [ -n "$cuerpo" ]; then
        args+=(-H "Content-Type: application/json" -d "$cuerpo")
    fi

    local salida codigo
    salida="$(curl "${args[@]}")"
    codigo="$(printf '%s' "$salida" | tail -n 1)"
    RESPUESTA="$(printf '%s' "$salida" | sed '$d')"

    if [ "$codigo" = "$esperado" ]; then
        OK=$((OK + 1))
        printf '  \033[0;32m[OK]\033[0m   %-3s %-62s %s\n' "$codigo" "$descripcion" "(esperado $esperado)"
    else
        FALLIDAS=$((FALLIDAS + 1))
        FALLOS="${FALLOS}
  - ${descripcion}: se esperaba ${esperado} y se obtuvo ${codigo}"
        printf '  \033[0;31m[FALLA]\033[0m %-3s %-62s %s\n' "$codigo" "$descripcion" "(esperado $esperado)"
        printf '          respuesta: %s\n' "$(printf '%s' "$RESPUESTA" | head -c 300)"
    fi
}

# Extrae un valor simple del JSON de la ultima respuesta.
leer() {
    printf '%s' "$RESPUESTA" | python -c "
import json,sys
try:
    d = json.load(sys.stdin)
except Exception:
    print(''); sys.exit()
for parte in '$1'.split('.'):
    if d is None: break
    d = d.get(parte) if isinstance(d, dict) else None
print('' if d is None else d)
"
}

iniciar_sesion() {
    local usuario="$1" password="$2"
    RESPUESTA="$(curl -s -X POST "$BASE/api/auth/login" \
        -H "Content-Type: application/json" \
        -d "{\"usuario\":\"$usuario\",\"password\":\"$password\"}")"
    leer accessToken
}

echo
azul "============================================================"
azul " PRUEBAS FUNCIONALES - API GIMNASIO"
azul " Destino: $BASE"
azul " Fecha:   $(date '+%Y-%m-%d %H:%M:%S')"
azul "============================================================"

# ===========================================================================
azul $'\n1) DISPONIBILIDAD Y CONEXION A LA BASE DE DATOS'
# ===========================================================================
probar "GET /api/health responde sin autenticacion" 200 GET "/api/health"

# ===========================================================================
azul $'\n2) AUTENTICACION CON JWT'
# ===========================================================================
probar "Login de ADMIN con credenciales correctas" 200 POST "/api/auth/login" "" \
    '{"usuario":"admin","password":"Admin123$"}'
TOKEN_ADMIN="$(leer accessToken)"
REFRESH_ADMIN="$(leer refreshToken)"

probar "Login aceptando el correo en lugar del usuario" 200 POST "/api/auth/login" "" \
    '{"usuario":"socio@gym.local","password":"Socio123$"}'

probar "Login con contraseña incorrecta" 401 POST "/api/auth/login" "" \
    '{"usuario":"admin","password":"ClaveEquivocada1"}'

probar "Login con un usuario inexistente" 401 POST "/api/auth/login" "" \
    '{"usuario":"no_existe","password":"Cualquiera123"}'

probar "Login sin contraseña (validacion de Data Annotations)" 400 POST "/api/auth/login" "" \
    '{"usuario":"admin"}'

probar "Perfil del usuario autenticado" 200 GET "/api/auth/perfil" "$TOKEN_ADMIN"

TOKEN_ENTRENADOR="$(iniciar_sesion entrenador 'Entrenador123$')"
TOKEN_SOCIO="$(iniciar_sesion socio 'Socio123$')"

if [ -z "$TOKEN_ADMIN" ] || [ -z "$TOKEN_ENTRENADOR" ] || [ -z "$TOKEN_SOCIO" ]; then
    rojo "No se pudieron obtener los tres tokens. Se interrumpen las pruebas."
    exit 1
fi

# ===========================================================================
azul $'\n3) PROTECCION DE RUTAS'
# ===========================================================================
probar "Ruta protegida sin token" 401 GET "/api/socios"
probar "Ruta protegida con un token manipulado" 401 GET "/api/socios" "abc.def.ghi"
probar "Ruta protegida con token valido de ADMIN" 200 GET "/api/socios" "$TOKEN_ADMIN"

# ===========================================================================
azul $'\n4) REFRESCO Y ROTACION DE TOKENS'
# ===========================================================================
probar "Refresco con un refresh token vigente" 200 POST "/api/auth/refresh" "" \
    "{\"refreshToken\":\"$REFRESH_ADMIN\"}"
REFRESH_NUEVO="$(leer refreshToken)"
TOKEN_ADMIN="$(leer accessToken)"

probar "Reutilizar el refresh token ya rotado se rechaza" 401 POST "/api/auth/refresh" "" \
    "{\"refreshToken\":\"$REFRESH_ADMIN\"}"

probar "Tras detectar la reutilizacion, el token nuevo tambien queda revocado" 401 POST "/api/auth/refresh" "" \
    "{\"refreshToken\":\"$REFRESH_NUEVO\"}"

probar "Refresco con un token inexistente" 401 POST "/api/auth/refresh" "" \
    '{"refreshToken":"token-que-no-existe"}'

# El admin vuelve a iniciar sesion porque se revocaron sus sesiones.
TOKEN_ADMIN="$(iniciar_sesion admin 'Admin123$')"
REFRESH_ADMIN="$(leer refreshToken)"

# ===========================================================================
azul $'\n5) CONTROL DE ACCESO POR ROL'
# ===========================================================================
probar "SOCIO no puede listar todos los socios" 403 GET "/api/socios" "$TOKEN_SOCIO"
probar "ENTRENADOR no puede listar todos los socios" 403 GET "/api/socios" "$TOKEN_ENTRENADOR"
probar "ENTRENADOR no puede registrar entrenadores" 403 POST "/api/entrenadores" "$TOKEN_ENTRENADOR" \
    '{"userName":"intruso","email":"intruso@gym.local","password":"Intruso123"}'
probar "SOCIO no puede crear planes de membresia" 403 POST "/api/membresias" "$TOKEN_SOCIO" \
    '{"nombre":"Plan pirata","duracionDias":30,"precio":1}'
probar "SOCIO no puede registrar asistencias" 403 POST "/api/asistencias" "$TOKEN_SOCIO" \
    '{"socioId":1}'
probar "SOCIO no puede ver el historial global de asistencias" 403 GET "/api/asistencias" "$TOKEN_SOCIO"
probar "ENTRENADOR si puede consultar el listado de entrenadores" 200 GET "/api/entrenadores" "$TOKEN_ENTRENADOR"
probar "SOCIO no puede consultar el listado de entrenadores" 403 GET "/api/entrenadores" "$TOKEN_SOCIO"
probar "Cualquier autenticado consulta el catalogo de membresias" 200 GET "/api/membresias" "$TOKEN_SOCIO"
probar "Cualquier autenticado consulta el catalogo de ejercicios" 200 GET "/api/ejercicios" "$TOKEN_SOCIO"

# ===========================================================================
azul $'\n6) PROPIEDAD DE RECURSOS (un socio solo ve lo suyo)'
# ===========================================================================
probar "SOCIO consulta su propio perfil" 200 GET "/api/socios/mi-perfil" "$TOKEN_SOCIO"
probar "SOCIO consulta su propia ficha por id" 200 GET "/api/socios/1" "$TOKEN_SOCIO"
probar "SOCIO consulta su propio historial de asistencias" 200 GET "/api/asistencias/mi-historial" "$TOKEN_SOCIO"
probar "SOCIO consulta sus propias membresias" 200 GET "/api/membresias/mis-membresias" "$TOKEN_SOCIO"
probar "ENTRENADOR consulta los socios que tiene asignados" 200 GET "/api/socios/asignados" "$TOKEN_ENTRENADOR"
probar "ENTRENADOR consulta a un socio asignado" 200 GET "/api/socios/1" "$TOKEN_ENTRENADOR"
probar "ADMIN consulta a cualquier socio" 200 GET "/api/socios/1" "$TOKEN_ADMIN"

# ===========================================================================
azul $'\n7) ALTA DE PLANES DE MEMBRESIA (solo ADMIN)'
# ===========================================================================
probar "ADMIN crea un plan de membresia" 201 POST "/api/membresias" "$TOKEN_ADMIN" \
    "{\"nombre\":\"Prueba $SUFIJO\",\"descripcion\":\"Plan creado por las pruebas\",\"duracionDias\":30,\"precio\":120.50,\"esRenovable\":true}"
MEMBRESIA_ID="$(leer membresiaId)"

probar "No se admite un plan con nombre duplicado" 409 POST "/api/membresias" "$TOKEN_ADMIN" \
    "{\"nombre\":\"Prueba $SUFIJO\",\"duracionDias\":30,\"precio\":120.50}"

probar "No se admite una duracion de 0 dias" 400 POST "/api/membresias" "$TOKEN_ADMIN" \
    "{\"nombre\":\"Invalido $SUFIJO\",\"duracionDias\":0,\"precio\":10}"

probar "No se admite un precio negativo" 400 POST "/api/membresias" "$TOKEN_ADMIN" \
    "{\"nombre\":\"Invalido2 $SUFIJO\",\"duracionDias\":30,\"precio\":-5}"

probar "Consulta de un plan inexistente" 404 GET "/api/membresias/999999" "$TOKEN_ADMIN"

# ===========================================================================
azul $'\n8) ALTA DE SOCIOS (transaccion Users + UserRoles + Socios)'
# ===========================================================================
probar "ADMIN registra un socio con membresia inicial" 201 POST "/api/socios" "$TOKEN_ADMIN" \
    "{\"userName\":\"socio_$SUFIJO\",\"email\":\"socio_$SUFIJO@gym.local\",\"password\":\"Socio2025x\",\"phoneNumber\":\"+51999111222\",\"fechaNacimiento\":\"1999-05-10\",\"genero\":\"M\",\"alturaCm\":178,\"pesoKg\":75.5,\"emergenciaNombre\":\"Contacto Prueba\",\"emergenciaTelefono\":\"+51999333444\",\"membresiaId\":$MEMBRESIA_ID}"
SOCIO_NUEVO_ID="$(leer socioId)"

probar "No se admite un nombre de usuario duplicado" 409 POST "/api/socios" "$TOKEN_ADMIN" \
    "{\"userName\":\"socio_$SUFIJO\",\"email\":\"otro_$SUFIJO@gym.local\",\"password\":\"Socio2025x\"}"

probar "No se admite un correo duplicado" 409 POST "/api/socios" "$TOKEN_ADMIN" \
    "{\"userName\":\"otro_$SUFIJO\",\"email\":\"socio_$SUFIJO@gym.local\",\"password\":\"Socio2025x\"}"

probar "No se admite un correo con formato invalido" 400 POST "/api/socios" "$TOKEN_ADMIN" \
    "{\"userName\":\"malcorreo$SUFIJO\",\"email\":\"esto-no-es-correo\",\"password\":\"Socio2025x\"}"

probar "No se admite una contraseña debil" 400 POST "/api/socios" "$TOKEN_ADMIN" \
    "{\"userName\":\"debil$SUFIJO\",\"email\":\"debil_$SUFIJO@gym.local\",\"password\":\"123\"}"

probar "No se admite un genero fuera de M, F u O" 400 POST "/api/socios" "$TOKEN_ADMIN" \
    "{\"userName\":\"genero$SUFIJO\",\"email\":\"genero_$SUFIJO@gym.local\",\"password\":\"Socio2025x\",\"genero\":\"X\"}"

probar "No se admite una fecha de nacimiento futura" 422 POST "/api/socios" "$TOKEN_ADMIN" \
    "{\"userName\":\"futuro$SUFIJO\",\"email\":\"futuro_$SUFIJO@gym.local\",\"password\":\"Socio2025x\",\"fechaNacimiento\":\"2099-01-01\"}"

probar "No se admite una membresia inicial inexistente" 404 POST "/api/socios" "$TOKEN_ADMIN" \
    "{\"userName\":\"sinplan$SUFIJO\",\"email\":\"sinplan_$SUFIJO@gym.local\",\"password\":\"Socio2025x\",\"membresiaId\":999999}"

probar "El socio rechazado no quedo a medio crear (rollback)" 401 POST "/api/auth/login" "" \
    "{\"usuario\":\"sinplan$SUFIJO\",\"password\":\"Socio2025x\"}"

probar "El socio creado si puede iniciar sesion" 200 POST "/api/auth/login" "" \
    "{\"usuario\":\"socio_$SUFIJO\",\"password\":\"Socio2025x\"}"
TOKEN_SOCIO_NUEVO="$(leer accessToken)"

probar "El socio nuevo no puede ver la ficha de otro socio" 403 GET "/api/socios/1" "$TOKEN_SOCIO_NUEVO"

# ===========================================================================
azul $'\n9) ALTA DE ENTRENADORES (solo ADMIN) Y ASIGNACIONES N:N'
# ===========================================================================
probar "ADMIN registra un entrenador" 201 POST "/api/entrenadores" "$TOKEN_ADMIN" \
    "{\"userName\":\"entre_$SUFIJO\",\"email\":\"entre_$SUFIJO@gym.local\",\"password\":\"Entrena2025x\",\"especialidad\":\"Funcional\",\"certificaciones\":\"ACSM-CPT\"}"
ENTRENADOR_NUEVO_ID="$(leer entrenadorId)"

probar "ADMIN asigna el entrenador al socio nuevo" 204 POST "/api/socios/$SOCIO_NUEVO_ID/entrenadores/$ENTRENADOR_NUEVO_ID" "$TOKEN_ADMIN"
probar "No se admite asignar dos veces el mismo entrenador" 409 POST "/api/socios/$SOCIO_NUEVO_ID/entrenadores/$ENTRENADOR_NUEVO_ID" "$TOKEN_ADMIN"
probar "No se admite asignar un entrenador inexistente" 404 POST "/api/socios/$SOCIO_NUEVO_ID/entrenadores/999999" "$TOKEN_ADMIN"

TOKEN_ENTRENADOR_NUEVO="$(iniciar_sesion "entre_$SUFIJO" 'Entrena2025x')"

probar "El entrenador nuevo consulta a su socio asignado" 200 GET "/api/socios/$SOCIO_NUEVO_ID" "$TOKEN_ENTRENADOR_NUEVO"
probar "El entrenador nuevo NO puede ver a un socio que no tiene asignado" 403 GET "/api/socios/1" "$TOKEN_ENTRENADOR_NUEVO"

# Segundo socio, tambien asignado al entrenador nuevo. Se usa mas adelante para
# probar el registro de asistencias por parte del ENTRENADOR, de modo que cada
# prueba de asistencia trabaje sobre un socio sin visitas previas en el dia y el
# script se pueda volver a ejecutar sin chocar con la regla de una entrada diaria.
probar "ADMIN registra un segundo socio para las pruebas de asistencia" 201 POST "/api/socios" "$TOKEN_ADMIN" \
    "{\"userName\":\"socio2_$SUFIJO\",\"email\":\"socio2_$SUFIJO@gym.local\",\"password\":\"Socio2025x\",\"membresiaId\":$MEMBRESIA_ID}"
SOCIO2_ID="$(leer socioId)"

probar "ADMIN asigna el segundo socio al entrenador nuevo" 204 POST "/api/socios/$SOCIO2_ID/entrenadores/$ENTRENADOR_NUEVO_ID" "$TOKEN_ADMIN"

# ===========================================================================
azul $'\n10) CONTRATACION DE MEMBRESIAS (transaccion)'
# ===========================================================================
probar "ADMIN contrata un plan para el socio demo" 201 POST "/api/membresias/asignar" "$TOKEN_ADMIN" \
    "{\"socioId\":1,\"membresiaId\":$MEMBRESIA_ID,\"montoPagado\":120.50,\"notas\":\"Contratacion de prueba\"}"
CONTRATACION_ID="$(leer socioMembresiaId)"

probar "No se admite contratar para un socio inexistente" 404 POST "/api/membresias/asignar" "$TOKEN_ADMIN" \
    "{\"socioId\":999999,\"membresiaId\":$MEMBRESIA_ID}"

probar "ADMIN pausa la membresia contratada" 200 PATCH "/api/membresias/contratadas/$CONTRATACION_ID/estado" "$TOKEN_ADMIN" \
    '{"estado":"PAUSADA","notas":"Pausa de prueba"}'

probar "No se admite un estado fuera del CHECK de la tabla" 400 PATCH "/api/membresias/contratadas/$CONTRATACION_ID/estado" "$TOKEN_ADMIN" \
    '{"estado":"INVENTADO"}'

probar "ADMIN reactiva la membresia" 200 PATCH "/api/membresias/contratadas/$CONTRATACION_ID/estado" "$TOKEN_ADMIN" \
    '{"estado":"ACTIVA"}'

probar "No se admite repetir el estado actual" 409 PATCH "/api/membresias/contratadas/$CONTRATACION_ID/estado" "$TOKEN_ADMIN" \
    '{"estado":"ACTIVA"}'

# ===========================================================================
azul $'\n11) CONTROL DE ASISTENCIAS Y SUS REGLAS DE NEGOCIO'
# ===========================================================================
probar "ADMIN registra la entrada del socio nuevo" 201 POST "/api/asistencias" "$TOKEN_ADMIN" \
    "{\"socioId\":$SOCIO_NUEVO_ID,\"observaciones\":\"Entrada registrada por las pruebas\"}"
ASISTENCIA_ID="$(leer asistenciaId)"

probar "No se admite una segunda entrada el mismo dia" 409 POST "/api/asistencias" "$TOKEN_ADMIN" \
    "{\"socioId\":$SOCIO_NUEVO_ID}"

probar "No se admite una entrada con fecha futura" 422 POST "/api/asistencias" "$TOKEN_ADMIN" \
    "{\"socioId\":$SOCIO2_ID,\"fechaHoraEntrada\":\"2099-01-01T10:00:00\"}"

probar "No se admite registrar la entrada de un socio inexistente" 404 POST "/api/asistencias" "$TOKEN_ADMIN" \
    '{"socioId":999999}'

probar "La salida no puede ser anterior a la entrada (CHECK de la tabla)" 422 PUT "/api/asistencias/$ASISTENCIA_ID/salida" "$TOKEN_ADMIN" \
    '{"fechaHoraSalida":"2020-01-01T08:00:00"}'

probar "ADMIN registra la salida" 200 PUT "/api/asistencias/$ASISTENCIA_ID/salida" "$TOKEN_ADMIN" \
    '{"observaciones":"Salida registrada por las pruebas"}'

probar "No se admite registrar la salida dos veces" 409 PUT "/api/asistencias/$ASISTENCIA_ID/salida" "$TOKEN_ADMIN" \
    '{}'

probar "ENTRENADOR registra la entrada de su socio asignado" 201 POST "/api/asistencias" "$TOKEN_ENTRENADOR_NUEVO" \
    "{\"socioId\":$SOCIO2_ID}"

probar "ENTRENADOR no puede registrar la entrada de un socio ajeno" 403 POST "/api/asistencias" "$TOKEN_ENTRENADOR_NUEVO" \
    '{"socioId":1}'

probar "SOCIO consulta su historial tras la visita" 200 GET "/api/asistencias/mi-historial" "$TOKEN_SOCIO"
probar "SOCIO no puede consultar el historial de otro socio" 403 GET "/api/asistencias/socio/$SOCIO_NUEVO_ID" "$TOKEN_SOCIO"

# ===========================================================================
azul $'\n12) PROCEDIMIENTOS ALMACENADOS'
# ===========================================================================
probar "usp_MembresiasPorVencer via GET /api/membresias/por-vencer" 200 GET "/api/membresias/por-vencer?dias=60" "$TOKEN_ADMIN"
probar "ENTRENADOR no puede consultar las membresias por vencer" 403 GET "/api/membresias/por-vencer" "$TOKEN_ENTRENADOR"
probar "Se rechazan dias de anticipacion fuera de rango" 422 GET "/api/membresias/por-vencer?dias=5000" "$TOKEN_ADMIN"
probar "usp_ResumenAsistenciasPorSocio via GET /api/asistencias/mi-resumen" 200 GET "/api/asistencias/mi-resumen" "$TOKEN_SOCIO"
probar "Resumen de un socio concreto para el ADMIN" 200 GET "/api/asistencias/resumen/1" "$TOKEN_ADMIN"
probar "El resumen rechaza un rango de fechas invertido" 422 GET "/api/asistencias/resumen/1?desde=2026-12-31&hasta=2026-01-01" "$TOKEN_ADMIN"
probar "El resumen de un socio inexistente devuelve 422 del procedimiento" 422 GET "/api/asistencias/resumen/999999" "$TOKEN_ADMIN"

# ===========================================================================
azul $'\n13) PLANES DE ENTRENAMIENTO (transaccion cabecera + detalle)'
# ===========================================================================
probar "ADMIN crea un ejercicio" 201 POST "/api/ejercicios" "$TOKEN_ADMIN" \
    "{\"nombre\":\"Remo $SUFIJO\",\"descripcion\":\"Remo con barra\",\"grupoMuscular\":\"Espalda\"}"
EJERCICIO_ID="$(leer ejercicioId)"

probar "No se admite un ejercicio con nombre duplicado" 409 POST "/api/ejercicios" "$TOKEN_ADMIN" \
    "{\"nombre\":\"Remo $SUFIJO\",\"grupoMuscular\":\"Espalda\"}"

probar "ENTRENADOR crea la rutina de su socio asignado" 201 POST "/api/rutinas" "$TOKEN_ENTRENADOR_NUEVO" \
    "{\"socioId\":$SOCIO_NUEVO_ID,\"nombre\":\"Rutina $SUFIJO\",\"objetivo\":\"Fuerza general\",\"ejercicios\":[{\"ejercicioId\":$EJERCICIO_ID,\"orden\":1,\"series\":4,\"repeticiones\":8,\"descansoSegundos\":90},{\"ejercicioId\":1,\"orden\":2,\"series\":3,\"repeticiones\":12}]}"
RUTINA_ID="$(leer rutinaId)"

probar "ENTRENADOR no puede crear una rutina para un socio ajeno" 403 POST "/api/rutinas" "$TOKEN_ENTRENADOR_NUEVO" \
    "{\"socioId\":1,\"nombre\":\"Rutina ajena\",\"ejercicios\":[]}"

probar "No se admite una rutina con un ejercicio inexistente" 422 POST "/api/rutinas" "$TOKEN_ADMIN" \
    "{\"socioId\":1,\"nombre\":\"Rutina invalida $SUFIJO\",\"ejercicios\":[{\"ejercicioId\":999999,\"orden\":1}]}"

probar "No se admite repetir el mismo ejercicio en la rutina" 400 POST "/api/rutinas" "$TOKEN_ADMIN" \
    "{\"socioId\":1,\"nombre\":\"Rutina repetida $SUFIJO\",\"ejercicios\":[{\"ejercicioId\":1,\"orden\":1},{\"ejercicioId\":1,\"orden\":2}]}"

probar "No se admite repetir el orden dentro de la rutina" 400 POST "/api/rutinas" "$TOKEN_ADMIN" \
    "{\"socioId\":1,\"nombre\":\"Orden repetido $SUFIJO\",\"ejercicios\":[{\"ejercicioId\":1,\"orden\":1},{\"ejercicioId\":2,\"orden\":1}]}"

probar "No se admite una fecha de fin anterior a la de inicio" 400 POST "/api/rutinas" "$TOKEN_ADMIN" \
    "{\"socioId\":1,\"nombre\":\"Fechas invalidas $SUFIJO\",\"fechaInicio\":\"2026-06-01\",\"fechaFin\":\"2026-01-01\",\"ejercicios\":[]}"

probar "ENTRENADOR agrega un ejercicio a la rutina" 200 POST "/api/rutinas/$RUTINA_ID/ejercicios" "$TOKEN_ENTRENADOR_NUEVO" \
    '{"ejercicioId":2,"orden":3,"series":3,"repeticiones":10}'

probar "No se admite agregar dos veces el mismo ejercicio" 409 POST "/api/rutinas/$RUTINA_ID/ejercicios" "$TOKEN_ENTRENADOR_NUEVO" \
    '{"ejercicioId":2,"orden":4}'

probar "No se admite un orden ya ocupado en la rutina" 409 POST "/api/rutinas/$RUTINA_ID/ejercicios" "$TOKEN_ENTRENADOR_NUEVO" \
    '{"ejercicioId":3,"orden":3}'

probar "ENTRENADOR quita un ejercicio de la rutina" 200 DELETE "/api/rutinas/$RUTINA_ID/ejercicios/2" "$TOKEN_ENTRENADOR_NUEVO"

probar "El socio consulta su plan de entrenamiento" 200 GET "/api/rutinas/mi-plan" "$TOKEN_SOCIO_NUEVO"
probar "El socio no puede modificar su rutina" 403 PUT "/api/rutinas/$RUTINA_ID" "$TOKEN_SOCIO_NUEVO" \
    '{"nombre":"Rutina modificada por el socio","activa":true}'
probar "El socio no puede eliminar su rutina" 403 DELETE "/api/rutinas/$RUTINA_ID" "$TOKEN_SOCIO_NUEVO"
probar "El socio demo no puede ver la rutina de otro socio" 403 GET "/api/rutinas/$RUTINA_ID" "$TOKEN_SOCIO"
probar "Consulta de una rutina inexistente" 404 GET "/api/rutinas/999999" "$TOKEN_ADMIN"

# ===========================================================================
azul $'\n14) FILTRO DE SEGURIDAD PROPIO: CUENTA DESACTIVADA'
# ===========================================================================
probar "El token del socio nuevo funciona antes de la baja" 200 GET "/api/socios/mi-perfil" "$TOKEN_SOCIO_NUEVO"
probar "ADMIN da de baja al socio nuevo" 204 DELETE "/api/socios/$SOCIO_NUEVO_ID" "$TOKEN_ADMIN"
probar "El mismo token deja de servir tras la baja (filtro propio)" 401 GET "/api/socios/mi-perfil" "$TOKEN_SOCIO_NUEVO"
probar "El socio dado de baja ya no puede iniciar sesion" 401 POST "/api/auth/login" "" \
    "{\"usuario\":\"socio_$SUFIJO\",\"password\":\"Socio2025x\"}"
probar "No se admite dar de baja dos veces al mismo socio" 409 DELETE "/api/socios/$SOCIO_NUEVO_ID" "$TOKEN_ADMIN"
probar "ADMIN reactiva al socio" 204 PATCH "/api/socios/$SOCIO_NUEVO_ID/reactivar" "$TOKEN_ADMIN"
probar "Tras la reactivacion vuelve a poder iniciar sesion" 200 POST "/api/auth/login" "" \
    "{\"usuario\":\"socio_$SUFIJO\",\"password\":\"Socio2025x\"}"

# ===========================================================================
azul $'\n15) CIERRE DE SESION Y CAMBIO DE CONTRASEÑA'
# ===========================================================================
TOKEN_SOCIO_NUEVO="$(iniciar_sesion "socio_$SUFIJO" 'Socio2025x')"
REFRESH_SOCIO_NUEVO="$(leer refreshToken)"

probar "Cambio de contraseña con la actual incorrecta" 401 POST "/api/auth/cambiar-password" "$TOKEN_SOCIO_NUEVO" \
    '{"passwordActual":"NoEsLaMia1","passwordNueva":"NuevaClave2026","confirmarPassword":"NuevaClave2026"}'

probar "Cambio de contraseña con confirmacion que no coincide" 400 POST "/api/auth/cambiar-password" "$TOKEN_SOCIO_NUEVO" \
    '{"passwordActual":"Socio2025x","passwordNueva":"NuevaClave2026","confirmarPassword":"OtraCosa2026"}'

probar "Cambio de contraseña correcto" 204 POST "/api/auth/cambiar-password" "$TOKEN_SOCIO_NUEVO" \
    '{"passwordActual":"Socio2025x","passwordNueva":"NuevaClave2026","confirmarPassword":"NuevaClave2026"}'

probar "El cambio de contraseña revoco los refresh tokens" 401 POST "/api/auth/refresh" "" \
    "{\"refreshToken\":\"$REFRESH_SOCIO_NUEVO\"}"

probar "La contraseña anterior ya no sirve" 401 POST "/api/auth/login" "" \
    "{\"usuario\":\"socio_$SUFIJO\",\"password\":\"Socio2025x\"}"

probar "La contraseña nueva si funciona" 200 POST "/api/auth/login" "" \
    "{\"usuario\":\"socio_$SUFIJO\",\"password\":\"NuevaClave2026\"}"
TOKEN_SOCIO_NUEVO="$(leer accessToken)"
REFRESH_SOCIO_NUEVO="$(leer refreshToken)"

probar "Cierre de sesion del dispositivo actual" 204 POST "/api/auth/logout" "$TOKEN_SOCIO_NUEVO" \
    "{\"refreshToken\":\"$REFRESH_SOCIO_NUEVO\"}"

probar "El refresh token cerrado ya no se puede usar" 401 POST "/api/auth/refresh" "" \
    "{\"refreshToken\":\"$REFRESH_SOCIO_NUEVO\"}"

# ===========================================================================
azul $'\n16) PAGINACION Y FILTROS'
# ===========================================================================
probar "Listado de socios con paginacion" 200 GET "/api/socios?page=1&pageSize=5" "$TOKEN_ADMIN"
probar "Listado de socios filtrando por texto" 200 GET "/api/socios?buscar=socio" "$TOKEN_ADMIN"
probar "Listado de socios con membresia vigente" 200 GET "/api/socios?conMembresiaVigente=true" "$TOKEN_ADMIN"
probar "Se rechaza un numero de pagina invalido" 400 GET "/api/socios?page=0" "$TOKEN_ADMIN"
probar "Se rechaza un tamaño de pagina mayor al permitido" 400 GET "/api/socios?pageSize=5000" "$TOKEN_ADMIN"
probar "Filtro de ejercicios por grupo muscular" 200 GET "/api/ejercicios?grupoMuscular=Espalda" "$TOKEN_ADMIN"
probar "Filtro de membresias por rango de precio" 200 GET "/api/membresias?precioMinimo=100&precioMaximo=200" "$TOKEN_ADMIN"
probar "Se rechaza un rango de precios invertido" 422 GET "/api/membresias?precioMinimo=200&precioMaximo=100" "$TOKEN_ADMIN"

# ===========================================================================
azul $'\n17) LIMPIEZA'
# ===========================================================================
probar "ADMIN desactiva el plan de prueba" 204 DELETE "/api/membresias/$MEMBRESIA_ID" "$TOKEN_ADMIN"
probar "ADMIN desactiva el ejercicio de prueba" 204 DELETE "/api/ejercicios/$EJERCICIO_ID" "$TOKEN_ADMIN"
probar "ADMIN desactiva el entrenador de prueba" 204 DELETE "/api/entrenadores/$ENTRENADOR_NUEVO_ID" "$TOKEN_ADMIN"
probar "ADMIN desactiva el socio de prueba" 204 DELETE "/api/socios/$SOCIO_NUEVO_ID" "$TOKEN_ADMIN"
probar "ADMIN desactiva el segundo socio de prueba" 204 DELETE "/api/socios/$SOCIO2_ID" "$TOKEN_ADMIN"

# ===========================================================================
echo
azul "============================================================"
azul " RESULTADO"
azul "============================================================"
printf '  Pruebas ejecutadas : %s\n' "$TOTAL"
verde "$(printf '  Correctas          : %s' "$OK")"

if [ "$FALLIDAS" -gt 0 ]; then
    rojo "$(printf '  Fallidas           : %s' "$FALLIDAS")"
    rojo "$FALLOS"
    echo
    exit 1
fi

printf '  Fallidas           : 0\n'
echo
verde " TODAS LAS PRUEBAS PASARON"
echo
exit 0
