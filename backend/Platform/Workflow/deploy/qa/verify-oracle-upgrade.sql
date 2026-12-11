declare
    found number;
    last_write number;
begin
    select count(*) into found from wf_upgrade_writes w cross join wf_upgrade_window m
        where w.at_time between m.started_at and m.ended_at;
    if found=0 then raise_application_error(-20020,'No commits during upgrade.'); end if;
    select max(n) into last_write from wf_upgrade_writes;
    select count(*) into found from definitions where def_key='demo.online.1' and row_version=last_write
        and dbms_lob.compare(document,to_nclob('committed-'||last_write))=0;
    if found<>1 then raise_application_error(-20021,'Last committed document was lost.'); end if;
    select count(*) into found from definitions where def_key like 'demo.online.%' and def_key<>'demo.online.1'
        and dbms_lob.compare(document,to_nclob('initial-'||replace(def_key,'demo.online.','')))=0;
    if found<>999 then raise_application_error(-20022,'Historical documents changed.'); end if;
    select count(*) into found from user_tab_columns where data_type='NCLOB' and (table_name,column_name,nullable) in
        (('CASES','DATA','N'),('CASES','PARTICIPANTS','N'),('CASES','STEP_ACTORS','N'),('CASES','ARRIVALS','N'),
         ('DEFINITIONS','DOCUMENT','N'),('TASKS','INPUTS','Y'),('HISTORY','INPUTS','Y'),('HISTORY','DETAILS','Y'),
         ('JOBS','INPUT','N'),('JOBS','RESULT','Y'),('KEPT_MESSAGES','PAYLOAD','N'));
    if found<>11 then raise_application_error(-20023,'Incorrect type or nullability after migration.'); end if;
    select count(*) into found from user_indexes where status='UNUSABLE';
    if found<>0 then raise_application_error(-20024,'Unusable indexes remain.'); end if;
    select count(*) into found from user_constraints where status<>'ENABLED';
    if found<>0 then raise_application_error(-20025,'Disabled constraints remain.'); end if;
    select count(*) into found from user_tables where substr(table_name,1,5)='WF_R_';
    if found<>0 then raise_application_error(-20026,'Interim tables remain.'); end if;
    update definitions set document=to_nclob(rpad('x',2000,'x'))||to_nclob(rpad('y',2000,'y')) where def_key='demo.online.2';
    select dbms_lob.getlength(document) into found from definitions where def_key='demo.online.2';
    if found<>4000 then raise_application_error(-20027,'Long document was truncated.'); end if;
    rollback;
end;
/
