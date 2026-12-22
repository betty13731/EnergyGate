<?php
class Model_Test extends Zend_Db_Table
{

    protected $_name = 'power';
  
 
    public function fetchEntries($dts)
    {
      if (date('d',strtotime($dts))== 1)
      {
         $dts1 = strtotime("-1 day",strtotime($dts));
       //  echo date('Y-m-1 00:00:00', $dts1);
      }
      else
     {
           $dts1 = strtotime($dts);

     }
      $sql = "SELECT a.group_id AS group_id,
                     a.caption AS group_name,
                     IFNULL((SELECT COUNT(*) FROM dev_to_grop d where d.group_id = a.group_id),0) AS count,
		     IFNULL(CASE  WHEN b.k >0 THEN '+' WHEN b.k < 0 THEN '-' ELSE '' END,'') AS sign,
		     IFNULL(c.caption,'') AS caption,
		     IFNULL(c.device_id,0) AS device_id,
		     IFNULL(c.addr,0) AS addr,
		     IFNULL(POW.ap,0) *IFNULL(b.k,0)  AS ap,
		     IFNULL(c.cnst* 24*datediff('".date('Y-m-d 00:00:00',strtotime($dts))."','".date('Y-m-01 00:00:00',$dts1)."'),0)*IFNULL(b.k,0) AS cnt,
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
		e.datetimestamp >='".date('Y-m-01 00:00:00',$dts1)."' AND
		e.datetimestamp < '".date('Y-m-d 00:00:00',strtotime($dts))."'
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
					 WHERE datetimestamp <= '".date('Y-m-d 00:00:00',strtotime($dts))."'
					 GROUP BY device_id) POW2 
	     ON c.device_id = POW2.device_id 

where a.deps <> 0
ORDER BY a.deps,sign, device_id";
                                
     // echo $sql;

      return $this->getAdapter()->query($sql)->fetchAll();
    }
     public function getTree()
  {  
            $sql="SELECT q2.id AS id,
              q2.parent AS parent,
              LEVEL AS level,
              a.doc_id as doc_id,
              IFNULL(a.koe,'') as koe,
              a.NAME AS name,
              a.TYPE AS type,
              IFNULL(a.SIGN,'') AS sign,
              IF(IFNULL(a.type_id_t,'')!='',IFNULL(a.type_id_t,''),IFNULL(a.type_id,'')) AS type_id,
              IFNULL(a.tag,'') AS tag    
      FROM    (SELECT  id, parent, IF(ancestry, @cl := @cl + 1, level + @cl) AS LEVEL
               FROM    (
                      SELECT  TRUE AS ancestry, _id AS id, parent, LEVEL
                      FROM    (
                              SELECT  @r AS _id,
                                      (
                                      SELECT  @r := parent
                                      FROM    tree_schema
                                      WHERE   id = _id
                                      ) AS parent,
                                      @l := @l + 1 AS level
                              FROM    (
                                      SELECT  @r := 0,
                                              @l := 0,
                                              @cl := 0
                                      ) vars,
                                      tree_schema h
                              WHERE   @r <> 0
                              ORDER BY
                                      level DESC
                              ) qi
                      UNION ALL
                      SELECT  FALSE, hi.id, parent, LEVEL
                      FROM    (
                              SELECT  _tree_schema_hierarchy_by_parent(id) AS id, @level AS LEVEL
                              FROM    (
                                      SELECT  @start_with :=0,
                                              @id := @start_with,
                                              @level := 0
                                      ) vars, tree_schema
                              WHERE   @id IS NOT NULL
                              ) ho
                      JOIN    tree_schema hi
                      ON      hi.id = ho.id
                      ) q
              ) q2
              INNER JOIN tree_schema a ON a.id = q2.id";
              
      return $this->getAdapter()->query($sql)->fetchAll();                 
  }
   public function getIndata($dts,$type)
  {  
      // $dts = $dts.' 00:00:00';
     //  echo ($dts);
       $dts1 = date('Y-m-01 00:00:00',strtotime($dts));
       if ($type == 'power' ){
          $sql="select  b.device_id as id,
                        b.addr as addr,
                        b.data as data,
                        b.auto as auto,
                        IFNULL(b.k,0) as k,
                        IFNULL(POW11.ap,'') AS ap1,
                        IFNULL(b.klf,0) as klf,
                        case when IFNULL(ENRG1.ap,'')='' then '' else round(ENRG1.ap,1) end  AS ap2,
                        case when IFNULL(ENRG2.ap,'')='' then '' else round(ENRG2.ap,1) end  AS ap3,
                        b.caption AS name,
                        CASE WHEN b.cnst=0 THEN '' ELSE round(b.cnst* 24*datediff('".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."','".$dts1."'),0) END as ap_c,
                        CASE WHEN b.cnst=0 THEN '' ELSE round(b.cnst*24,2) END as cnst      	
                FROM devices b 
                     LEFT JOIN    
                    (SELECT  device_id AS device_id,round(SUM(ap),0) as ap
			               FROM (SELECT c.device_id AS device_id,
				                   min(e.datetimestamp) AS datetimestamp,
						               avg(e.ap*c.klf) AS ap
				                   FROM devices c, power e
				                   WHERE e.device_id = c.device_id AND e.datetimestamp >='".$dts1."' AND e.datetimestamp < '".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."'
			                     group by c.device_id,
				                            DATE_FORMAT(e.datetimestamp,'%Y'),
				                            DATE_FORMAT(e.datetimestamp,'%m'),
				                            DATE_FORMAT(e.datetimestamp,'%d'),
				                            DATE_FORMAT(e.datetimestamp,'%H')
				                   ) POW1    
				             GROUP BY device_id
			             ) POW11 ON POW11.device_id = b.device_id
			             LEFT JOIN    
                     (SELECT x.device_id as device_id,round(x.ap,1) as ap 
                       FROM energy x
                       INNER JOIN 
                      (SELECT device_id, max(inquiry_datetimestamp) AS inquiry_datetimestamp 
                       from energy 
                       WHERE inquiry_datetimestamp BETWEEN '".date('Y-m-d 23:15:00',strtotime("-1 days",strtotime($dts1)))."' AND '".$dts1."'
                       GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.inquiry_datetimestamp = xx.inquiry_datetimestamp
                   			) ENRG1 ON ENRG1.device_id = b.device_id 
            				LEFT JOIN    
            			(SELECT x.device_id as device_id,round(x.ap,1) as ap 
                   FROM energy x
                   INNER JOIN 
                 (SELECT device_id, max(inquiry_datetimestamp) AS inquiry_datetimestamp 
                  from energy
                  WHERE inquiry_datetimestamp BETWEEN '".date('Y-m-d 23:15:00',strtotime("-1 days",strtotime("+1 day",strtotime($dts))))."' AND '".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."'
                   GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.inquiry_datetimestamp = xx.inquiry_datetimestamp
        			) ENRG2 ON ENRG2.device_id = b.device_id
			             	where b.DATA='".$type."'
      			  order by b.device_id";			
			}
		  if ($type == 'energy'){
          $sql="select  b.device_id as id,
                        b.addr as addr,
                        b.data as data,
                        b.auto as auto,
                        IFNULL(b.k,0) as k,
                        IFNULL(b.klf,0) as klf,
                        case when IFNULL(ENRG1.ap,'')='' then '' else round(ENRG1.ap,1) end  AS ap1,
                        case when IFNULL(ENRG2.ap,'')='' then '' else round(ENRG2.ap,1) end  AS ap2,
                        b.caption AS name,
                        '' as ap_c,
                        '' as cnst
                FROM devices b 
                     LEFT JOIN    
                     (SELECT x.device_id as device_id,round(x.ap,1) as ap 
                       FROM energy x
                       INNER JOIN 
                      (SELECT device_id, max(inquiry_datetimestamp) AS inquiry_datetimestamp 
                       from energy 
                       WHERE inquiry_datetimestamp BETWEEN '".date('Y-m-d 23:30:00',strtotime("-1 days",strtotime($dts1)))."' AND '".$dts1."'
                       GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.inquiry_datetimestamp = xx.inquiry_datetimestamp
                   			) ENRG1 ON ENRG1.device_id = b.device_id
            				LEFT JOIN    
            			(SELECT x.device_id as device_id,round(x.ap,1) as ap 
                   FROM energy x
                   INNER JOIN 
                 (SELECT device_id, max(inquiry_datetimestamp) AS inquiry_datetimestamp 
                  from energy
                  WHERE inquiry_datetimestamp BETWEEN '".date('Y-m-d 00:00:00',strtotime("-1 days",strtotime("+1 day",strtotime($dts))))."' AND '".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."'
                   GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.inquiry_datetimestamp = xx.inquiry_datetimestamp
        			) ENRG2 ON ENRG2.device_id = b.device_id
            	where b.DATA='".$type."'	
	     			  order by b.device_id";			
			}
// 			if ($type == 'energydata'){
//           $sql="select  b.device_id as id,
//                         b.addr as addr,
//                         b.data as data,
//                         b.auto as auto,
//                         case when IFNULL(ENRG1.ap,'')='' then '' else round(ENRG1.ap,1) end AS ap1,
//                         case when IFNULL(ENRG2.ap,'')='' then '' else round(ENRG2.ap,1) end  AS ap2,
//                         IFNULL(b.k,0) as k,
//                         IFNULL(b.klf,0) as klf,
//                         b.caption AS name,
//                         CASE WHEN b.cnst=0 THEN '' ELSE round(b.cnst* 24*datediff('".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."','".$dts1."'),0) END as ap_c,
//                         CASE WHEN b.cnst=0 THEN '' ELSE round(b.cnst*24,0) END as cnst      	
//                 FROM devices b 
//                     	LEFT JOIN  
//                       (SELECT x.device_id as device_id,round(x.CumulativeEnergy,1) as ap 
//                        FROM energy.energydata x
//                        INNER JOIN 
//                       (SELECT device_id, max(dts) AS dts from energy.energydata WHERE dts BETWEEN '".date('Y-m-d 23:30:00',strtotime("-1 days",strtotime($dts1)))."' AND '".$dts1."'
//                        GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.dts = xx.dts
//               			) ENRG1 ON ENRG1.device_id = b.addr
//                   	LEFT JOIN  
//                       (SELECT x.device_id as device_id,round(x.CumulativeEnergy,1) as ap 
//                        FROM energy.energydata x
//                        INNER JOIN 
//                       (SELECT device_id, max(dts) AS dts from energy.energydata WHERE dts BETWEEN '".date('Y-m-d 00:00:00',strtotime("-1 days",strtotime("+1 day",strtotime($dts))))."' AND '".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."'
//                        GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.dts = xx.dts
//               			) ENRG2 ON ENRG2.device_id = b.addr
//                	where b.DATA='".$type."'	
// 	      			  order by b.device_id";			
// 			}
   return $this->getAdapter()->query($sql)->fetchAll();                 
  }

}
 