# Especificación de funcionalidad: App de respaldos multidestino

**Rama**: `001-respaldos-multidestino`
**Creada**: 2026-12-13
**Estado**: Borrador
**Entrada**: "Una app de escritorio que respalde las carpetas de datos de mi abuelo (como las bases de World Office) en varios destinos, a una hora fija, con una interfaz muy simple."

## Escenarios de usuario y pruebas *(obligatorio)*

### Historia de usuario 1: Respaldo programado multidestino (Prioridad: P1)

Como usuario no técnico, quiero que mis carpetas de datos se respalden solas a una hora fija en varios destinos, para no perder mi información si falla un disco.

**Por qué esta prioridad**: es el valor principal de la app; sin esto no hay respaldo.

**Prueba independiente**: se configura una tarea con un origen y tres destinos, se deja llegar la hora y se comprueba que el archivo comprimido existe e íntegro en los tres destinos.

**Escenarios de aceptación**:

1. **Dado** una tarea con un origen y tres destinos programada a las 6:00 p. m., **cuando** llega esa hora, **entonces** se genera un archivo comprimido con el mismo nombre en una carpeta con el mismo nombre en cada destino.
2. **Dado** que el respaldo terminó, **cuando** se compara cada archivo copiado con su original, **entonces** el checksum de cada archivo coincide.
3. **Dado** un respaldo programado, **cuando** se genera el archivo, **entonces** su nombre sigue el formato `tarea_AAAA-MM-DD_programado`.

---

### Historia de usuario 2: Respaldo manual con un botón (Prioridad: P2)

Como usuario no técnico, quiero hacer un respaldo cuando yo quiera con un solo botón, para guardar mis datos antes de un cambio importante.

**Por qué esta prioridad**: da control directo al usuario sin depender del horario.

**Prueba independiente**: se elige una tarea, se pulsa "Hacer backup" y se comprueba el archivo en todos los destinos.

**Escenarios de aceptación**:

1. **Dado** la lista de tareas a la izquierda, **cuando** el usuario elige una y pulsa "Hacer backup", **entonces** se ejecuta el respaldo en todos sus destinos.
2. **Dado** un respaldo manual, **cuando** se genera el archivo, **entonces** su nombre sigue el formato `tarea_AAAA-MM-DD_manual`.

---

### Historia de usuario 3: Ver el estado de un vistazo (Prioridad: P2)

Como usuario no técnico, quiero ver con colores si mis respaldos salieron bien, para saber si debo hacer algo sin entender detalles técnicos.

**Por qué esta prioridad**: el usuario necesita confiar en que el respaldo funciona.

**Prueba independiente**: se simulan tres resultados (éxito, fallo de un destino, fallo total) y se verifica el color en la pantalla principal y en la bandeja del sistema.

**Escenarios de aceptación**:

1. **Dado** que la última tarea salió bien en todos los destinos, **cuando** el usuario abre la app, **entonces** ve su estado en verde.
2. **Dado** que falló al menos un destino, **cuando** el usuario abre la app, **entonces** ve el estado en amarillo y un aviso sin leer que dice qué destino falló.
3. **Dado** que la tarea falló por completo, **cuando** el usuario abre la app, **entonces** ve el estado en rojo y un aviso sin leer.
4. **Dado** la app en segundo plano, **cuando** el usuario mira la bandeja del sistema, **entonces** el icono muestra el color del último estado y al pulsarlo abre la app.

---

### Historia de usuario 4: Aviso de programa abierto (Prioridad: P3)

Como usuario no técnico, quiero que la app me avise si un programa abierto impide el respaldo, para cerrarlo y que el respaldo se haga.

**Por qué esta prioridad**: evita respaldos incompletos de archivos en uso.

**Prueba independiente**: se deja abierto el programa que usa los archivos del origen, se lanza la tarea y se verifica el aviso.

**Escenarios de aceptación**:

1. **Dado** que un programa tiene archivos del origen en uso, **cuando** va a correr la tarea, **entonces** la app muestra una notificación propia que pide cerrar ese programa, por ejemplo "Cierra World Office para que se ejecute el respaldo".
2. **Dado** que el usuario cerró el programa, **cuando** se reintenta la tarea, **entonces** el respaldo se ejecuta normalmente.

---

### Casos límite

- ¿Qué pasa si un destino no está disponible (por ejemplo, el disco externo desconectado)? Se copia en los demás destinos, la tarea queda "completada con advertencias" y se crea un aviso.
- ¿Qué pasa si un destino está dentro del mismo origen? La app avisa al configurar la tarea.
- ¿Qué pasa si el usuario nunca cierra el programa que bloquea los archivos? Se muestra el aviso y se reintenta cada 5 minutos durante 30 minutos; si sigue bloqueado, la tarea se marca en rojo con un aviso sin leer.
- ¿Qué pasa si se llena un destino? Ese destino se marca como fallido, los demás reciben su copia y la tarea queda en amarillo ("completada con advertencias").

## Requisitos *(obligatorio)*

### Requisitos funcionales

- **RF-001**: El sistema DEBE permitir crear tareas con un nombre, uno o más orígenes y uno o más destinos, sin un límite fijo de destinos.
- **RF-002**: El sistema DEBE ejecutar cada tarea automáticamente a la hora configurada.
- **RF-003**: El sistema DEBE permitir ejecutar una tarea manualmente con un solo botón "Hacer backup".
- **RF-004**: El sistema DEBE generar por ejecución un archivo comprimido con el mismo nombre, en una carpeta con el mismo nombre, en cada destino.
- **RF-005**: El sistema DEBE nombrar cada archivo como `tarea_AAAA-MM-DD_tipo`, donde tipo es `manual` o `programado`, para que el orden por nombre coincida con el orden por fecha.
- **RF-006**: El sistema DEBE verificar la integridad de cada archivo copiado comparando su checksum con el del original.
- **RF-007**: El sistema DEBE detectar si un programa tiene en uso archivos del origen y avisar con una notificación propia de la app que pida cerrarlo.
- **RF-008**: El sistema DEBE continuar el respaldo en los destinos disponibles si uno falla, y marcar la tarea como "completada con advertencias".
- **RF-009**: El sistema DEBE avisar al configurar una tarea si un destino está dentro del mismo origen.
- **RF-010**: El sistema DEBE mostrar en la pantalla principal el estado de las últimas tareas y un panel de avisos sin leer.
- **RF-011**: El sistema DEBE mostrar el estado con un semáforo: verde (éxito), amarillo (falló algún destino) y rojo (falló la tarea).
- **RF-012**: El sistema DEBE mostrar un icono en la bandeja del sistema con el color del último estado, que abra la app al pulsarlo.
- **RF-013**: El sistema DEBE ofrecer una interfaz lo más simple posible para un usuario no técnico, con el detalle técnico aparte para quien quiera monitorear.
- **RF-014**: El sistema NUNCA DEBE borrar ni sobrescribir un respaldo existente verificado.

### Entidades clave

- **Tarea**: nombre, orígenes, destinos, hora programada, estado de la última ejecución.
- **Origen**: carpeta de datos que se respalda.
- **Destino**: ubicación donde se guarda la copia (disco interno, disco externo, nube).
- **Ejecución**: una corrida de una tarea, con fecha, tipo (manual o programado), resultado por destino y checksum.
- **Aviso**: mensaje para el usuario sobre una ejecución, con estado leído o sin leer.

## Criterios de éxito *(obligatorio)*

### Resultados medibles

- **CE-001**: Un usuario no técnico hace un respaldo manual en menos de 3 clics y sin ayuda.
- **CE-002**: El 100 % de los archivos copiados pasan la verificación de checksum o quedan reportados como fallidos.
- **CE-003**: El usuario identifica si su último respaldo salió bien solo por el color, sin leer texto.
- **CE-004**: Si un destino falla, los demás destinos reciben su copia en el 100 % de los casos.
