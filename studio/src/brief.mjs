import {lookup} from 'node:dns/promises'
import {request} from 'node:https'
import {isIP,BlockList} from 'node:net'
import {join} from 'node:path'
import {readFileSync,readdirSync} from 'node:fs'
import {root,must,str,Issue,cleanText} from './base.mjs'
const deny=new BlockList()
for(const rule of ['0.0.0.0/8','10.0.0.0/8','100.64.0.0/10','127.0.0.0/8','169.254.0.0/16','172.16.0.0/12','192.0.0.0/24','192.0.2.0/24','192.88.99.0/24','192.168.0.0/16','198.18.0.0/15','198.51.100.0/24','203.0.113.0/24','224.0.0.0/3']){
 const [ip,bits]=rule.split('/');deny.addSubnet(ip,Number(bits),'ipv4')
}
export function pageURL(value){
 let url
 try{url=new URL(str(value,800))}catch{throw new Issue('badURL')}
 must(url.protocol==='https:'&&!url.username&&!url.password&&!url.port&&!url.search&&!url.hash&&!isIP(url.hostname)&&/^[a-z0-9.-]+\.[a-z]{2,24}$/i.test(url.hostname)&&!/\.(?:local|internal|test|invalid|localhost)$/i.test(url.hostname),'badURL')
 return url
}
export const publicIP=a=>isIP(a)===4&&!deny.check(a,'ipv4')
