<?php
class Model_Deps extends Zend_Db_Table
{
    protected $_name = 'power';
    public function fetchEntries($dts)
    {   
       $dts1 = strtotime("1 day",strtotime($dts));
       //  echo date('Y-m-1 00:00:00', $dts1);
    
      $sql = "SELECT a.group_id AS group_id,
                     a.caption AS group_name,
                     IFNULL((SELECT COUNT(*) FROM dev_to_grop d where d.group_id = a.group_id),0) AS count,
		     IFNULL(CASE  WHEN b.k >0 THEN '+' WHEN b.k < 0 THEN '-' ELSE '' END,'') AS sign,
		     IFNULL(c.caption,'') AS caption,
		     IFNULL(c.device_id,0) AS device_id,
		     IFNULL(c.addr,0) AS addr,
		     IFNULL(POW.ap,0) *IFNULL(b.k,0)  AS ap,
		     IFNULL(c.cnst* 24*datediff('".date('Y-m-d 00:00:00',$dts1)."','".date('Y-m-01 00:00:00',strtotime($dts))."'),0)*IFNULL(b.k,0) AS cnt,
		     IFNULL(last_time,'-') AS last_time
FROM groups a LEFT JOIN 
     dev_to_grop b  ON a.group_id  = b.group_id LEFT JOIN 
	  devices c ON c.device_id = b.device_id LEFT JOIN 
(
SELECT device_id,
       SUM(ap) AS ap
FROM 
(SELECT c.device_id AS device_id,
        min(e.datetimestamp) AS datetimestamp,
		  avg(e.ap*c.klf) AS ap
FROM devices c, power e
WHERE e.device_id = c.device_id AND
		e.datetimestamp >='".date('Y-m-01 00:00:00',strtotime($dts))."' AND
		e.datetimestamp < '".date('Y-m-d 00:00:00',$dts1)."'
group by c.device_id,
         DATE_FORMAT(e.datetimestamp,'%Y'),
         DATE_FORMAT(e.datetimestamp,'%m'),
         DATE_FORMAT(e.datetimestamp,'%d'),
         DATE_FORMAT(e.datetimestamp,'%H')
) POW1 
GROUP BY device_id
) POW ON POW.device_id = c.device_id
 LEFT JOIN (select device_id, 
	                    max(datetimestamp) AS last_time 
					 FROM power
					 WHERE datetimestamp <= '".date('Y-m-d 00:00:00',$dts1)."'
					 GROUP BY device_id) POW2 
	     ON c.device_id = POW2.device_id 

where a.deps <> 0
ORDER BY a.deps,device_id";
                                
     // echo $sql;
      return $this->getAdapter()->query($sql)->fetchAll();
    }

}
 