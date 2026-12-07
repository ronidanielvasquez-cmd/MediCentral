# MediCentral

### Expediente Médico Centralizado

Sistema web para gestionar pacientes, citas, consultas médicas, recetas y exámenes de laboratorio, centralizando el expediente clínico de cada paciente.




\


**Universidad Nacional Autónoma de Honduras (UNAH)**
Ingeniería en Sistemas · Fundamentos de Bases de Datos
Proyecto académico — Tercera entrega · 2026

---

## Capturas

\<table>   \<tr>     \<td align="center">\<b>Inicio de sesión\</b>\<br>\<img src="Documentation/capturas/login.png" width="400">\</td>     \<td align="center">\<b>Inicio\</b>\<br>\<img src="Documentation/capturas/inicio.png" width="400">\</td>   \</tr>   \<tr>     \<td align="center">\<b>Pacientes\</b>\<br>\<img src="Documentation/capturas/pacientes.png" width="400">\</td>     \<td align="center">\<b>Agenda de citas\</b>\<br>\<img src="Documentation/capturas/citas.png" width="400">\</td>   \</tr>   \<tr>     \<td align="center">\<b>Consulta médica\</b>\<br>\<img src="Documentation/capturas/consulta.png" width="400">\</td>     \<td align="center">\<b>Expediente del paciente\</b>\<br>\<img src="Documentation/capturas/expediente.png" width="400">\</td>   \</tr>   \<tr>     \<td align="center">\<b>Línea de tiempo\</b>\<br>\<img src="Documentation/capturas/expediente-linea-tiempo.png" width="400">\</td>     \<td align="center">\<b>Gráficas de signos vitales\</b>\<br>\<img src="Documentation/capturas/expediente-graficas.png" width="400">\</td>   \</tr> \</table>

---

## Características principales

- **Inicio:** estadísticas y resumen de la actividad del centro médico.
- **Usuarios y personas:** registro y administración de información personal y cuentas de acceso.
- **Pacientes:** registro, búsqueda, expedientes y alergias.
- **Centros y personal:** administración de sedes, consultorios, doctores y enfermeros.
- **Citas:** programación, reprogramación y cancelación con validación de horarios.
- **Consultas médicas:** registro de signos vitales y diagnósticos.
- **Recetas:** registro de medicamentos, validación de alergias y generación de PDF.
- **Laboratorio:** órdenes de exámenes y registro de resultados.
- **Expediente clínico:** historial, línea de tiempo, gráficas y exportación a PDF.

---

## Arquitectura

La aplicación utiliza una arquitectura cliente-servidor. El frontend se comunica con dos API que gestionan las operaciones y acceden a SQL Server.

```mermaid
flowchart LR
    A["React + Vite"] --> B["API C#<br/>ASP.NET Core"]
    A --> C["API Node.js<br/>Express"]
    B --> D[("SQL Server")]
    C --> D
```

- **API C#:** usuarios, pacientes, administración, citas, recordatorios y expediente.
- **API Node.js:** consultas médicas, signos vitales, diagnósticos, alergias, recetas y exámenes.
- Ambas API utilizan autenticación mediante JWT con la misma clave de firma.

---

## Tecnologías

| Componente           | Tecnología                |
| -------------------- | ------------------------- |
| Frontend             | React 18 y Vite           |
| API administrativa   | C#, ASP.NET Core y Dapper |
| API clínica          | Node.js y Express         |
| Base de datos        | Microsoft SQL Server      |
| Control de versiones | Git y GitHub              |

---

## Estructura del repositorio

```text
MediCentral/
├── Backend/
│   ├── API-CSharp/
│   └── API-Node/
├── Frontend/
│   └── Aplicacion-PC/
├── Database/
│   ├── DDL/
│   ├── DML/
│   ├── Vistas/
│   ├── Funciones/
│   └── Procedimientos/
├── Documentation/
│   └── capturas/
└── README.md
```

---

## Base de datos

La base de datos está desarrollada en SQL Server. Los scripts se encuentran organizados en las siguientes carpetas:

- `DDL`: creación de tablas y restricciones.
- `DML`: inserción de datos de prueba.
- `Vistas`: consultas almacenadas.
- `Funciones`: funciones definidas por el usuario.
- `Procedimientos`: procedimientos almacenados.

Orden de ejecución: **DDL → DML → Vistas → Funciones → Procedimientos**.

---

## Instalación y ejecución

**Requisitos:** Node.js 18 o superior, .NET SDK y SQL Server.

**1. API C#**

```bash
cd Backend/API-CSharp
dotnet run
```

Puerto: `5100`.

**2. API Node.js**

```bash
cd Backend/API-Node
npm install
npm start
```

Puerto: `4000`.

**3. Aplicación web**

```bash
cd Frontend/Aplicacion-PC
npm install
npm run dev
```

Puerto: `5173`.

Configurar previamente las conexiones a SQL Server y las variables de entorno necesarias. La clave JWT debe ser la misma en ambas API.

---

## Roles y seguridad

| Rol           | Funciones                                        |
| ------------- | ------------------------------------------------ |
| Administrador | Gestión general del sistema.                     |
| Doctor        | Consultas, diagnósticos, recetas y exámenes.     |
| Enfermero     | Consulta de información y programación de citas. |

El sistema utiliza contraseñas almacenadas mediante hash, autenticación JWT y bloqueo de cuentas durante 15 minutos después de cinco intentos fallidos.

---

## Documentación

En la carpeta `Documentation/` se encuentran:

- Diccionario de datos.
- Modelo entidad-relación y modelo relacional.
- Prototipos del sistema.
- Manual de usuario.
- Manual técnico.

---

## Equipo

| Integrante                           | Cuenta      |
| ------------------------------------ | ----------- |
| **Leonel Alejandro Enamorado Ramos** | 20251900275 |
| **Rony Daniel Vásquez Vásquez**      | 20231930060 |

**Asignatura:** Fundamentos de Bases de Datos
**Sección:** 1000
**Docente:** Óscar Guillermo Hernández Ramírez

**Universidad Nacional Autónoma de Honduras (UNAH)**
Departamento de Ingeniería en Sistemas

---

Proyecto académico · 2026
