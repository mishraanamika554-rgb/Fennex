# Fennex Backend – SharePoint, HotSync & Rig API

## Overview
This repository contains the backend and SharePoint development work completed as part of Fennex technical onboarding. It focuses on integrating SharePoint with SQL Server, developing REST APIs, managing customer rig information, and generating Excel and Word reports using OpenXML.

## Project Modules

### 1. SPFx Custom Form
- Developed a custom SharePoint form using SPFx, React, and TypeScript.
- Integrated with SharePoint Lists.
- Implemented CRUD operations for customer rig information.

### 2. HotSync (C#)
- Developed a C# application for SharePoint-to-SQL data synchronization.
- Uses Microsoft Graph to retrieve SharePoint list data.
- Synchronizes customer rig information with SQL Server.

### 3. RigApi (ASP.NET Core Web API)
- Built REST API endpoints using ASP.NET Core 8.
- Implemented CRUD operations using ADO.NET.
- Connected APIs with SQL Server.
- Added Excel (`.xlsx`) and Word (`.docx`) export endpoints using OpenXML SDK.

### 4. SQL Database
- Created database schema and tables.
- Implemented stored procedures for data management.
- Created SQL views for reporting.
- Maintained synchronization and record management.

## Technology Stack
- C#, ASP.NET Core 8
- SPFx, React, TypeScript
- Microsoft Graph API
- ADO.NET, SQL Server
- OpenXML SDK
- SharePoint Online
- Visual Studio, VS Code, SSMS

## Project Structure

```text
fennex-backend/
├── fennex-backend/
│   ├── HotSync/
│   │   ├── Models/
│   │   └── Services/
│   ├── RigApi/
│   │   ├── Controllers/
│   │   ├── Data/
│   │   ├── Models/
│   │   └── Services/
│   └── sql/
│
└── spfx/
    └── spfx-custom-form/
        └── src/
```

## Key Learnings
- SharePoint-to-SQL data synchronization.
- SPFx custom form development.
- REST API development using ASP.NET Core and ADO.NET.
- SQL database operations and stored procedures.
- Excel and Word report generation using OpenXML.

---

**Project:** Fennex Technical Onboarding  
**Focus:** Backend Development & SharePoint Integration
