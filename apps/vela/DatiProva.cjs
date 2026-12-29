// SPDX-License-Identifier: GPL-3.0-only
// Database artificiali per i test. Richiede Node con node:sqlite.
const f=require("node:fs"),{DatabaseSync}=require("node:sqlite");
const root="MockBackupPro";
if (f.existsSync(root)) throw Error("Cartella di prova già presente");
f.mkdirSync(root);
function plist(name,xml){
 f.writeFileSync(root+"/"+name+".plist",'<?xml version="1.0" encoding="UTF-8"?><plist version="1.0"><dict>'+xml+'</dict></plist>');
}
plist("Info","<key>Device Name</key><string>Test iPhone</string><key>Product Version</key><string>18</string>");
plist("Status","<key>SnapshotState</key><string>finished</string>");
plist("Manifest","<key>IsEncrypted</key><false/>");
const db=new DatabaseSync(root+"/Manifest.db");
db.exec("CREATE TABLE Files(fileID TEXT,domain TEXT,relativePath TEXT,flags INTEGER);");
function put(c,name,sql){
 const key=c.repeat(40);
 db.prepare("INSERT INTO Files VALUES(?, 'HomeDomain', ?,1)").run(key,name);
 f.mkdirSync(root+"/"+c+c);
 const h=new DatabaseSync(root+"/"+c+c+"/"+key);
 h.exec(sql);h.close();
}
put("a","Library/AddressBook/AddressBook.sqlitedb","CREATE TABLE ABPerson(First TEXT,Last TEXT,Organization TEXT); CREATE TABLE ABMultiValue(record_id INTEGER,property INTEGER,value TEXT); INSERT INTO ABPerson VALUES('Elena','Rossi','Test'); INSERT INTO ABMultiValue VALUES(1,3,'+39123456');");
put("b","Library/SMS/sms.db","CREATE TABLE message(date INTEGER,is_from_me INTEGER,service TEXT, text TEXT,handle_id INTEGER);CREATE TABLE handle(id TEXT);INSERT INTO message VALUES(760332000000000000,1,'SMS','Prova',1);INSERT INTO handle VALUES('+39123456');");
put("c","Library/Calendar/Calendar.sqlitedb","CREATE TABLE CalendarItem(summary TEXT,start_date INTEGER,end_date INTEGER);INSERT INTO CalendarItem VALUES('Incontro di prova',760332000,760335600);");
put("d","Library/Notes/NoteStore.sqlite","CREATE TABLE ZICCLOUDSYNCINGOBJECT(ZTITLE1 TEXT,ZSNIPPET TEXT,ZISPASSWORDPROTECTED INTEGER);INSERT INTO ZICCLOUDSYNCINGOBJECT VALUES('Titolo','Anteprima di prova',0),('Riservata','Esclusa',1);");
db.close();
