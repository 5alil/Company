# Run from a checkout with Docker, the .NET SDK and the repository's dotnet-ef tool.
# This test owns its database and publishes its random listener port on loopback only.
$ErrorActionPreference = 'Stop'
$backend = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
$container = 'workflow-upgrade-' + [Guid]::NewGuid().ToString('N').Substring(0,12)
$password = 'Qa' + [Guid]::NewGuid().ToString('N')
$writer = $null
$previousConnection = $env:ConnectionStrings__WorkflowDb
$previousTimeout = $env:Database__CommandTimeout

function Invoke-TestSql([string]$login, [string]$sql) {
    "whenever sqlerror exit failure rollback`nwhenever oserror exit failure`n$sql`nexit" |
        docker exec -i $container sqlplus -s $login
    if ($LASTEXITCODE) { throw "Oracle test SQL failed ($LASTEXITCODE)." }
}

function Update-TestDatabase([string[]]$target) {
    dotnet ef database update @target --project Platform/Workflow/src/Workflow.Infrastructure --startup-project Platform/Workflow/src/Workflow.Api --context WorkflowDbContext --configuration Release --no-build
    if ($LASTEXITCODE) { throw "EF migration failed ($LASTEXITCODE)." }
}

Push-Location $backend
try {
    docker run -d --name $container -p 127.0.0.1::1521 -e "ORACLE_PASSWORD=$password" -e APP_USER=WORKFLOW -e "APP_USER_PASSWORD=$password" gvenzl/oracle-free:23-slim-faststart
    if ($LASTEXITCODE) { throw 'Could not start test database.' }
    $deadline = [DateTime]::UtcNow.AddMinutes(5)
    do {
        docker exec $container healthcheck.sh *> $null
        if ($LASTEXITCODE -eq 0) { break }
        if ([DateTime]::UtcNow -gt $deadline) { throw 'Oracle startup timed out.' }
        Start-Sleep -Seconds 2
    } while ($true)
    $port = ((docker port $container 1521/tcp) -split ':')[-1]
    $env:ConnectionStrings__WorkflowDb = "User Id=WORKFLOW;Password=$password;Data Source=127.0.0.1:$port/FREEPDB1"
    $env:Database__CommandTimeout = '00:10:00'
    $login = "workflow/$password@//localhost/FREEPDB1"
    Invoke-TestSql '/ as sysdba' @'
alter session set container=FREEPDB1;
grant execute on sys.dbms_redefinition to workflow;
grant create materialized view, create trigger, create table to workflow;
'@
    dotnet tool restore
    if ($LASTEXITCODE) { throw 'Could not restore EF tool.' }
    dotnet build Platform/Workflow/src/Workflow.Api -c Release
    if ($LASTEXITCODE) { throw 'Workflow build failed.' }
    Update-TestDatabase @('20261211111420_OperationsWork')
    Invoke-TestSql $login @'
insert into definitions (id,def_key,version,scope,owner,status,name_en,name_ar,uses_starter,document,document_hash,created_at,row_version)
select sys_guid(),'demo.online.'||level,1,'*','demo','Draft','Online','Online',false,'initial-'||level,'test',systimestamp,1
from dual connect by level <= 1000;
create table wf_upgrade_writes (n number primary key, at_time timestamp default systimestamp);
create table wf_upgrade_window (started_at timestamp, ended_at timestamp);
'@
    $writer = Start-Job -ArgumentList $container,$login -ScriptBlock {
        param($name,$account)
        @'
whenever sqlerror exit failure rollback
declare finished number;
begin
    for n in 1..100000 loop
        update definitions set document='committed-'||n,row_version=n where def_key='demo.online.1';
        insert into wf_upgrade_writes(n) values(n);
        commit;
        if mod(n,10)=0 then
            select count(*) into finished from wf_upgrade_window where ended_at is not null;
            if finished > 0 then return; end if;
        end if;
        dbms_session.sleep(0.05);
    end loop;
    raise_application_error(-20010,'Migration timed out.');
end;
/
exit
'@ | docker exec -i $name sqlplus -s $account
        if ($LASTEXITCODE) { throw 'Legacy writer failed.' }
    }
    Invoke-TestSql $login @'
declare writes number;
begin
    for i in 1..100 loop
        select count(*) into writes from wf_upgrade_writes;
        if writes > 0 then exit; end if;
        dbms_session.sleep(0.1);
    end loop;
    if writes=0 then raise_application_error(-20011,'Writer did not start.'); end if;
    insert into wf_upgrade_window(started_at) values(systimestamp);
    commit;
end;
/
'@
    Update-TestDatabase
    Invoke-TestSql $login 'update wf_upgrade_window set ended_at=systimestamp;'
    if (-not (Wait-Job $writer -Timeout 60)) { throw 'Legacy writer did not finish.' }
    Receive-Job $writer -ErrorAction Stop
    Update-TestDatabase
    Invoke-TestSql $login (Get-Content -Raw (Join-Path $PSScriptRoot 'verify-oracle-upgrade.sql'))
} finally {
    docker rm -f -v $container | Out-Null
    if ($writer) { Remove-Job $writer -Force }
    $env:ConnectionStrings__WorkflowDb = $previousConnection
    $env:Database__CommandTimeout = $previousTimeout
    Pop-Location
}
