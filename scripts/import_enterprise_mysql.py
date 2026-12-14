"""Phase 3: import the IrajeInsight synthetic snapshot into local MySQL 8.
Run from project root. No DROP/TRUNCATE, no edits to other databases.
Install mysql-connector-python. Use --check-files for offline validation;
--reader provisions and verifies the separate analytics account after import.
All DATETIME values are stored as IST wall-clock values, not UTC.
"""
import argparse
import csv
import getpass
import json
from datetime import datetime, timedelta, timezone
from pathlib import Path

DB = 'iraje_insight'
HOST = '127.0.0.1'
READER = 'iraje_insight_reader'
IST = timezone(timedelta(hours=5, minutes=30))
SCHEMA = {
'departments': '''department_id INT PRIMARY KEY, name VARCHAR(100) NOT NULL UNIQUE, location VARCHAR(100) NOT NULL''',
'employees': '''employee_id INT PRIMARY KEY, name VARCHAR(150) NOT NULL, email VARCHAR(190) NOT NULL UNIQUE, department_id INT NOT NULL, designation VARCHAR(100) NOT NULL, status VARCHAR(20) NOT NULL, FOREIGN KEY (department_id) REFERENCES departments(department_id), INDEX ix_employee_department (department_id,status)''',
'resources': '''resource_id INT PRIMARY KEY, name VARCHAR(150) NOT NULL UNIQUE, resource_type VARCHAR(50) NOT NULL, sensitivity VARCHAR(20) NOT NULL, INDEX ix_resource_sensitivity (sensitivity)''',
'login_logs': '''login_id INT PRIMARY KEY, employee_id INT NOT NULL, login_time DATETIME NOT NULL, logout_time DATETIME NULL, status VARCHAR(20) NOT NULL, device VARCHAR(50) NOT NULL, FOREIGN KEY (employee_id) REFERENCES employees(employee_id), UNIQUE KEY uq_login_employee (login_id,employee_id), INDEX ix_login_time_status (login_time,status,employee_id), INDEX ix_login_employee_time (employee_id,login_time)''',
'access_sessions': '''session_id INT PRIMARY KEY, login_id INT NOT NULL, employee_id INT NOT NULL, resource_id INT NOT NULL, start_time DATETIME NOT NULL, end_time DATETIME NULL, duration_seconds INT UNSIGNED NOT NULL, status VARCHAR(20) NOT NULL, FOREIGN KEY (login_id,employee_id) REFERENCES login_logs(login_id,employee_id), FOREIGN KEY (resource_id) REFERENCES resources(resource_id), UNIQUE KEY uq_session_login_employee (session_id,login_id,employee_id), INDEX ix_access_start (start_time,resource_id), INDEX ix_access_employee (employee_id,start_time)''',
'security_events': '''event_id INT PRIMARY KEY, employee_id INT NOT NULL, login_id INT NOT NULL, session_id INT NULL, event_type VARCHAR(100) NOT NULL, severity VARCHAR(20) NOT NULL, event_time DATETIME NOT NULL, FOREIGN KEY (login_id,employee_id) REFERENCES login_logs(login_id,employee_id), FOREIGN KEY (session_id,login_id,employee_id) REFERENCES access_sessions(session_id,login_id,employee_id), INDEX ix_event_time_severity (event_time,severity), INDEX ix_event_employee (employee_id,event_time)''',
'document_catalog': '''document_id INT PRIMARY KEY, path VARCHAR(500) NOT NULL UNIQUE, kind VARCHAR(10) NOT NULL, title VARCHAR(200) NOT NULL, period CHAR(7) NULL, snapshot_cutoff DATETIME NOT NULL, INDEX ix_doc_period_kind (period,kind)''',
'dataset_metadata': '''snapshot_id INT PRIMARY KEY, synthetic BOOLEAN NOT NULL, seed INT NOT NULL, start_inclusive DATETIME NOT NULL, snapshot_cutoff_exclusive DATETIME NOT NULL, timezone_name VARCHAR(50) NOT NULL'''
}
COLUMNS = {
'departments': 'department_id name location',
'employees': 'employee_id name email department_id designation status',
'resources': 'resource_id name resource_type sensitivity',
'login_logs': 'login_id employee_id login_time logout_time status device',
'access_sessions': 'session_id login_id employee_id resource_id start_time end_time duration_seconds status',
'security_events': 'event_id employee_id login_id session_id event_type severity event_time',
'document_catalog': 'document_id path kind title period snapshot_cutoff',
'dataset_metadata': 'snapshot_id synthetic seed start_inclusive snapshot_cutoff_exclusive timezone_name'
}
TIMES = set('login_time logout_time start_time end_time event_time snapshot_cutoff start_inclusive snapshot_cutoff_exclusive'.split())
INTS = set('department_id employee_id resource_id login_id session_id event_id duration_seconds document_id snapshot_id seed synthetic'.split())

def convert(key, value):
    if value is None or value == '': return None
    if key in TIMES:
        dt = datetime.fromisoformat(value)
        if dt.tzinfo is None: raise ValueError(f'Missing timestamp offset: {key}')
        return dt.astimezone(IST).replace(tzinfo=None)
    if key in INTS: return int(value)
    return value

def read_rows(root, table, summary):
    cols = COLUMNS[table].split()
    if table == 'document_catalog':
        rows = json.loads((root/'json/document_catalog.json').read_text(encoding='utf-8'))
        for row in rows:
            path = (root/row['path']).resolve()
            if not path.is_relative_to(root.resolve()) or not path.is_file():
                raise ValueError(f'Invalid document path: {row["path"]}')
            yield tuple(convert(k,row[k]) for k in cols)
    elif table == 'dataset_metadata':
        row = {**summary, 'snapshot_id':1, 'timezone_name':'Asia/Kolkata'}
        yield tuple(convert(k,row[k]) for k in cols)
    else:
        with (root/'csv'/f'{table}.csv').open(encoding='utf-8-sig',newline='') as f:
            reader = csv.DictReader(f)
            if reader.fieldnames != cols: raise ValueError(f'Unexpected columns for {table}: {reader.fieldnames}')
            for row in reader:
                yield tuple(convert(k,row[k]) for k in cols)

def file_check(root, summary):
    counts = {**summary['row_counts'], 'document_catalog':sum(summary['document_counts'].values()), 'dataset_metadata':1}
    for table in SCHEMA:
        count = sum(1 for _ in read_rows(root,table,summary))
        if count != counts[table]: raise ValueError(f'{table}: expected {counts[table]}, got {count}')
        print(f'Files verified: {table}: {count:,}')
    return counts

def validate(cur, counts, summary):
    for table,expected in counts.items():
        cur.execute(f'SELECT COUNT(*) FROM `{table}`')
        actual=cur.fetchone()[0]
        if actual != expected: raise ValueError(f'{table}: expected {expected}, got {actual}')
        print(f'Database verified: {table}: {actual:,}')
    def metrics(lo, hi):
        cur.execute('''SELECT COUNT(*), COALESCE(SUM(status='Success'),0), COUNT(DISTINCT CASE WHEN status='Success' THEN employee_id END), COALESCE(SUM(status='Failed'),0) FROM login_logs WHERE login_time >= %s AND login_time < %s''',(lo,hi))
        values=list(cur.fetchone())
        cur.execute('SELECT COUNT(*) FROM access_sessions WHERE start_time >= %s AND start_time < %s',(lo,hi)); values += list(cur.fetchone())
        cur.execute("SELECT COUNT(*), COALESCE(SUM(severity='Critical'),0) FROM security_events WHERE event_time >= %s AND event_time < %s",(lo,hi)); values += list(cur.fetchone())
        keys=['Login attempts','Successful logins','Unique successful employees','Failed logins','Access sessions','Security events','Critical security events']
        return dict(zip(keys,map(int,values)))
    start=convert('start_inclusive',summary['start_inclusive']); cutoff=convert('snapshot_cutoff_exclusive',summary['snapshot_cutoff_exclusive'])
    periods=[('full_snapshot',start,cutoff,summary['full_snapshot']),('today_as_of_cutoff',cutoff.replace(hour=0,minute=0,second=0,microsecond=0),cutoff,summary['today_as_of_cutoff'])]
    for month, expected in summary['monthly'].items():
        lo=datetime.fromisoformat(month+'-01'); hi=(lo.replace(day=28)+timedelta(days=4)).replace(day=1)
        periods.append((month,lo,hi,expected))
    for name,lo,hi,expected in periods:
        actual=metrics(lo,hi)
        if actual!=expected: raise ValueError(f'{name}: actual {actual}; expected {expected}')
        print(f'Metrics verified: {name}: {actual}')

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--data',type=Path,default=Path('datasets/demo_enterprise'))
    p.add_argument('--check-files',action='store_true'); p.add_argument('--reader',action='store_true')
    p.add_argument('--admin-user',default='root')
    a=p.parse_args(); root=a.data.resolve()
    summary=json.loads((root/'json/validation_summary.json').read_text(encoding='utf-8'))
    if summary.get('synthetic') is not True: raise ValueError('Only the synthetic demo dataset is supported.')
    counts=file_check(root,summary)
    if a.check_files: return
    import mysql.connector
    pw=getpass.getpass(f'MySQL password for {a.admin_user}: ')
    cn=mysql.connector.connect(host=HOST,port=3306,user=a.admin_user,password=pw,connection_timeout=10,autocommit=False)
    cur=cn.cursor()
    try:
        if a.reader:
            cur.execute(f'USE `{DB}`'); validate(cur,counts,summary); cn.commit()
            reader_pw=getpass.getpass('Choose the dedicated reader password (keep it for backend): ')
            if len(reader_pw)<12 or reader_pw != getpass.getpass('Confirm reader password: '):
                raise ValueError('Passwords must match and be at least 12 characters.')
            # Do not reset or silently reuse an unrelated existing account.
            cur.execute("SELECT COUNT(*) FROM mysql.user WHERE User=%s AND Host=%s",(READER,HOST))
            if cur.fetchone()[0]:
                print('Reader account already exists; no password or grants changed. Verifying supplied password.')
            else:
                cur.execute("CREATE USER 'iraje_insight_reader'@'127.0.0.1' IDENTIFIED BY %s",(reader_pw,))
                for table in SCHEMA:
                    cur.execute(f"GRANT SELECT ON `{DB}`.`{table}` TO 'iraje_insight_reader'@'127.0.0.1'")
            cur.execute("SHOW GRANTS FOR 'iraje_insight_reader'@'127.0.0.1'")
            grants=[r[0] for r in cur.fetchall()]
            # Reject unexpected privileges or roles (including WITH GRANT OPTION).
            expected_prefixes=['GRANT USAGE ON *.* TO ']+[f'GRANT SELECT ON `{DB}`.`{table}` TO ' for table in SCHEMA]
            if len(grants)!=len(expected_prefixes) or not all(any(g.startswith(prefix) for g in grants) for prefix in expected_prefixes) or any('WITH GRANT OPTION' in g for g in grants):
                raise ValueError(f'Unexpected reader grants; inspect before use: {grants}')
            with mysql.connector.connect(host=HOST,port=3306,user=READER,password=reader_pw,database=DB,connection_timeout=10) as rc:
                with rc.cursor() as rcur:
                    rcur.execute('SELECT CURRENT_USER(), (SELECT COUNT(*) FROM employees)'); print('Reader login verified:',rcur.fetchone())
            print('READ-ONLY ACCOUNT VERIFIED'); return
        cur.execute(f'CREATE DATABASE IF NOT EXISTS `{DB}` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci')
        cur.execute(f'USE `{DB}`'); cur.execute('SHOW TABLES'); existing={r[0] for r in cur.fetchall()}
        if existing-set(SCHEMA): raise ValueError('Unexpected existing tables; stopping without overwriting data.')
        for table in existing:
            cur.execute(f'SELECT COUNT(*) FROM `{table}`')
            if cur.fetchone()[0]: raise ValueError('Database already contains records. No overwrite attempted. Use --reader to verify existing import.')
        for table,ddl in SCHEMA.items(): cur.execute(f'CREATE TABLE IF NOT EXISTS `{table}` ({ddl}) ENGINE=InnoDB')
        cn.commit()
        cn.start_transaction()
        for table in SCHEMA:
            cols=COLUMNS[table].split(); sql=f"INSERT INTO `{table}` ({','.join('`'+c+'`' for c in cols)}) VALUES ({','.join(['%s']*len(cols))})"
            batch=[]; total=0
            for row in read_rows(root,table,summary):
                batch.append(row)
                if len(batch)>=1000:
                    cur.executemany(sql,batch); total+=len(batch); batch.clear()
            if batch: cur.executemany(sql,batch); total+=len(batch)
            print(f'Inserted {table}: {total:,}')
        validate(cur,counts,summary)
        cn.commit(); print('IMPORT COMPLETE: all row counts and snapshot/monthly metrics match.')
    except Exception:
        cn.rollback(); raise
    finally:
        cur.close(); cn.close()

if __name__=='__main__': main()
