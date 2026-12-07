# Personal Finance App

Aplicação web de gestão de finanças pessoais que permite centralizar e organizar informação financeira, acompanhar receitas e despesas, gerir contas, definir orçamentos e monitorizar objetivos de poupança.

## Funcionalidades

- Registo e autenticação de utilizadores;
- Gestão de contas financeiras;
- Registo e consulta de receitas e despesas;
- Organização de movimentos por categorias;
- Definição e acompanhamento de orçamentos mensais;
- Análise de despesas e consulta de resumos financeiros;
- Criação e acompanhamento de metas de poupança;
- Dashboard com indicadores financeiros.

## Tecnologias utilizadas

| Componente | Tecnologias |
|---|---|
| Backend | C#, .NET 10 e ASP.NET Core |
| Acesso a dados | Entity Framework Core e Npgsql |
| Base de dados | PostgreSQL |
| Frontend | React e TypeScript |
| Ferramentas de desenvolvimento | Vite e ESLint |
| Ambiente de execução | Docker Compose |
| Controlo de versões | Git e GitHub |

## Pré-requisitos

Antes de executar o projeto, é necessário instalar:

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- [Node.js e npm](https://nodejs.org/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- [Git](https://git-scm.com/downloads)

## Instalação e execução

### 1. Obter o código

Clonar o repositório e entrar na pasta do projeto:

```bash
git clone <https://github.com/clarasofiacunha/C-.NET---NATIXIS>
cd personal-finance-app
```

### 2. Configurar a base de dados

Criar o ficheiro `.env` a partir do exemplo disponibilizado:

```bash
cp .env.example .env
```

No Windows PowerShell, pode ser utilizado:

```powershell
Copy-Item .env.example .env
```

Configurar as credenciais da base de dados no ficheiro `.env`, sem partilhar ou versionar informação sensível.

Iniciar o PostgreSQL através do Docker Compose:

```bash
docker compose up -d
```

### 3. Preparar o backend

Na pasta raiz do projeto, executar:

```bash
dotnet restore PersonalFinance.slnx
dotnet tool restore
```

Configurar a connection string através de User Secrets, utilizando as credenciais definidas para a base de dados:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=personal_finance;Username=UTILIZADOR;Password=PASSWORD" --project backend/PersonalFinance.Api
```

Aplicar as migrações da base de dados:

```bash
dotnet ef database update --project backend/PersonalFinance.Infrastructure --startup-project backend/PersonalFinance.Api
```

Compilar a solução:

```bash
dotnet build PersonalFinance.slnx
```

### 4. Preparar o frontend

Instalar as dependências:

```bash
cd frontend
npm ci
```

### 5. Executar a aplicação

O backend e o frontend devem ser iniciados em terminais separados.

**Backend:**

Na pasta raiz:

```bash
dotnet run --project backend/PersonalFinance.Api
```

**Frontend:**

Na pasta `frontend`:

```bash
npm run dev
```

A interface web fica disponível no endereço apresentado pelo Vite no terminal. A API fica disponível no endereço definido na configuração de execução do backend.

## Estrutura do projeto

```text
personal-finance-app/
├── backend/
│   ├── PersonalFinance.Api/
│   ├── PersonalFinance.Application/
│   ├── PersonalFinance.Domain/
│   ├── PersonalFinance.Infrastructure/
│   └── PersonalFinance.Tests/
├── frontend/
│   └── src/
├── docker-compose.yml
├── .env.example
├── PersonalFinance.slnx
└── dotnet-tools.json
```

O backend está organizado em quatro projetos, separados por responsabilidades:

- **Domain:** entidades e elementos fundamentais do domínio.
- **Application:** serviços, DTOs e interfaces.
- **Infrastructure:** persistência, autenticação e serviços externos.
- **Api:** endpoints HTTP e configuração da aplicação.

O projeto `PersonalFinance.Tests` contém os testes automatizados do backend.

## Testes

Para executar os testes automatizados do backend:

```bash
dotnet test backend/PersonalFinance.Tests/PersonalFinance.Tests.csproj
```

Para verificar o frontend:

```bash
cd frontend
npm run lint
npm run build
```

## Documentação da API

A API disponibiliza documentação interativa através do Swagger, em ambiente de desenvolvimento.

Depois de iniciar o backend, aceder ao endereço:

```text
http://localhost:5185/swagger
```

O Swagger permite consultar os endpoints disponíveis, os respetivos parâmetros e experimentar os pedidos HTTP.


## Conta de demonstração

Para experimentar a aplicação, pode ser utilizada a seguinte conta de demonstração:

| Campo | Valor |
|---|---|
| Email | `demo1@example.test` |
| Palavra-passe | `Demo123!Change` |
