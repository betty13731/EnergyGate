<?php
class Model_Blocktab extends Zend_Db_Table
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
                                
      return $this->getAdapter()->query($sql)->fetchAll();
    }
  public function getArchs($dts)
  {     
       $select_arch = "SELECT IFNULL(min(datetimestamp),0) as datetimestamp from archs where datetimestamp>='".date('Y-m-d 00:00:00',strtotime($dts))."'"; 
       $arch_date_array = $this->getAdapter()->query($select_arch)->fetch();
       $arch_date = $arch_date_array['datetimestamp'];
       if  ($arch_date == 0)      
       {
           $arch_date = date('Y-m-d 00:00:00',strtotime($dts));
       }  
     
       $select = $this->getAdapter()->select()
                      ->from('archs')
                      ->where("datetimestamp=?",$arch_date);   
       $row = $this->getAdapter()->query($select)->fetchAll(); 
        
       return $row;     
  }
 public function getTree($table, $choice,$dts,$date)
  {    
  if ($table=='tree_schema') { 
        if ($choice=='m') {
         $sql="SELECT q2.id AS id,
              q2.parent AS parent,
              LEVEL AS level,
              a.doc_id as doc_id,
              IFNULL(a.koe,'') as koe,
              a.NAME AS name,
              a.TYPE AS type,
              IFNULL(a.SIGN,'') AS sign,
              IF(IFNULL(a.type_id_t,'')!='',IFNULL(a.type_id_t,''),IFNULL(a.type_id,'')) AS type_id,
              IFNULL(a.tag,'') AS tag    , 
              IFNULL(a.chart,'N') AS chart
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
              INNER JOIN  tree_schema a ON a.id = q2.id";
              }
              else    {
              $sql="SELECT q2.id AS id,
              q2.parent AS parent,
              LEVEL AS level,
              a.doc_id as doc_id,
              IFNULL(a.koe,'') as koe,
              a.NAME AS name,
              a.TYPE AS type,
              IFNULL(a.SIGN,'') AS sign,
              IF(IFNULL(a.type_id_t,'')!='',IFNULL(a.type_id_t,''),IFNULL(a.type_id,'')) AS type_id,
              IFNULL(a.tag,'') AS tag  ,    
              IFNULL(a.chart,'N') AS chart  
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
            }
      }
      else {
     // if ($choice=='m')   echo $dts .'-'.date('Y-m-d 00:00:00',strtotime($date)); 
      $sql="SELECT q2.id AS id,
              q2.parent AS parent,
              LEVEL AS level,
              a.doc_id as doc_id,
              IFNULL(a.koe,'') as koe,
              a.NAME AS name,
              a.TYPE AS type,
              IFNULL(a.SIGN,'') AS sign,
              IF(a.choice = '".$choice."' and a.datetimestamp = '".date('Y-m-d 00:00:00',strtotime($dts))."' and a.datetimestamp = '".date('Y-m-d 00:00:00',strtotime($date))."',
                 IFNULL(a.type_id,''),
                 IF(IFNULL(a.type_id_t,'')!='',IFNULL(a.type_id_t,''),IFNULL(a.type_id,''))) AS type_id,
              IFNULL(a.tag,'') AS tag,    
              IFNULL(a.chart,'N') AS chart    
        FROM    (SELECT  id, parent, IF(ancestry, @cl := @cl + 1, level + @cl) AS LEVEL
               FROM    (
                      SELECT  TRUE AS ancestry, _id AS id, parent, LEVEL
                      FROM    (
                              SELECT  @r AS _id,
                                      (
                                      SELECT  @r := parent
                                      FROM    arch_tree_schema
                                      WHERE   id = _id and
                                              choice = '".$choice."' and
                                              datetimestamp = '".date('Y-m-d 00:00:00',strtotime($dts))."'
                                      ) AS parent,
                                      @l := @l + 1 AS level
                              FROM    (
                                      SELECT  @r := 0,
                                              @l := 0,
                                              @cl := 0
                                      ) vars,
                                      arch_tree_schema h
                              WHERE   @r <> 0 and
                                      h.choice = '".$choice."' and
                                      h.datetimestamp = '".date('Y-m-d 00:00:00',strtotime($dts))."'
                              ORDER BY
                                      level DESC
                              ) qi
                      UNION ALL
                      SELECT  FALSE, hi.id, parent, LEVEL
                      FROM    (
                              SELECT  _arch_schema_hierarchy_by_parent(id,'".$choice."','".date('Y-m-d 00:00:00',strtotime($dts))."') AS id, @level AS LEVEL
                              FROM    (
                                      SELECT  @start_with :=0,
                                              @id := @start_with,
                                              @level := 0
                                      ) vars, arch_tree_schema
                              WHERE   @id IS NOT NULL and
                                      choice = '".$choice."' and
                                      datetimestamp = '".date('Y-m-d 00:00:00',strtotime($dts))."'
                              ) ho
                      JOIN    arch_tree_schema hi
                      ON      hi.id = ho.id and
                              hi.choice = '".$choice."' and
                              hi.datetimestamp = '".date('Y-m-d 00:00:00',strtotime($dts))."'
                      ) q
              ) q2
              INNER JOIN  arch_tree_schema a ON a.id = q2.id and
                                      a.choice = '".$choice."' and
                                      a.datetimestamp = '".date('Y-m-d 00:00:00',strtotime($dts))."'";            
      }
     return $this->getAdapter()->query($sql)->fetchAll();                       
  }
   public function getIndata($dts,$type,$source,$choice,$arch_dts)
  {  
      // $dts = $dts.' 00:00:00';
     //  echo ($dts);
        $dts1 = date('Y-m-01 00:00:00',strtotime($dts));
        if ($source == 'arch_tree_schema') {       
        // настройки счетчиков с сохраненного расчетом
            if ($type == 'power' ){
                $sql="select  b.id as id,
                              b.addr as addr,
                              b.data as data,
                              b.auto as auto,
                              IF(b.fl='c',IFNULL(b.k,0),0) as k,
                              IF(IFNULL(POW11.ap,'')='','',round(POW11.ap*IFNULL(b.klf,1),1)) AS ap1,
                              IFNULL(b.klf,0) as klf,
                              IF(IFNULL(ENRG1.ap,'')='','',round(ENRG1.ap,1)) AS ap2,
                              IF(IFNULL(ENRG2.ap,'')='','',round(ENRG2.ap,1)) AS ap3,
                              b.name AS name,
                              IF(b.cnst=0,'',round(b.cnst*24*datediff('".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."','".$dts1."'),0)) as ap_c,
                              IF(b.cnst=0,'',round(b.cnst,4)) as cnst      	
                      FROM ".$source." b 
                           LEFT JOIN    
                          (SELECT  device_id AS device_id,SUM(ap) as ap
      			               FROM (SELECT e.device_id AS device_id,
      				                   min(e.datetimestamp) AS datetimestamp,
      						               avg(e.ap) AS ap
      				                   FROM  power e
      				                   WHERE e.datetimestamp >='".$dts1."' AND e.datetimestamp < '".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."'
      			                     group by e.device_id,
      				                            DATE_FORMAT(e.datetimestamp,'%Y'),
      				                            DATE_FORMAT(e.datetimestamp,'%m'),
      				                            DATE_FORMAT(e.datetimestamp,'%d'),
      				                            DATE_FORMAT(e.datetimestamp,'%H')
      				                   ) POW1    
      				             GROUP BY device_id
      			             ) POW11 ON POW11.device_id = b.id 
      			             LEFT JOIN    
                           (SELECT x.device_id as device_id,round(x.ap,1) as ap 
                             FROM energy x
                             INNER JOIN 
                            (SELECT device_id, max(inquiry_datetimestamp) AS inquiry_datetimestamp 
                             from energy 
                             WHERE inquiry_datetimestamp BETWEEN '".date('Y-m-d 23:15:00',strtotime("-1 days",strtotime($dts1)))."' AND '".$dts1."'
                             GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.inquiry_datetimestamp = xx.inquiry_datetimestamp
                         			) ENRG1 ON ENRG1.device_id = b.id 
                  				LEFT JOIN    
                  			(SELECT x.device_id as device_id,round(x.ap,1) as ap 
                         FROM energy x
                         INNER JOIN 
                       (SELECT device_id, max(inquiry_datetimestamp) AS inquiry_datetimestamp 
                        from energy
                        WHERE inquiry_datetimestamp BETWEEN '".date('Y-m-d 23:15:00',strtotime("-1 days",strtotime("+1 day",strtotime($dts))))."' AND '".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."'
                         GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.inquiry_datetimestamp = xx.inquiry_datetimestamp
              			) ENRG2 ON ENRG2.device_id = b.id 
      			             	where b.DATA='".$type."' and b.choice = '".$choice."' AND b.datetimestamp = '".date('Y-m-d 00:00:00',strtotime($arch_dts))."' AND b.doc_id = 100000
            			  order by b.id";			
      			 }
      			 if ($type == 'energy'){
                $sql="select  b.id as id,
                              b.addr as addr,
                              b.data as data,
                              b.auto as auto,
                              IF(b.fl='c',IFNULL(b.k,0), 0) as k,
                              IFNULL(b.klf,0) as klf,
                              IF(IFNULL(ENRG1.ap,'')='','',round(ENRG1.ap,1)) AS ap1,
                              IF(IFNULL(ENRG2.ap,'')='','',round(ENRG2.ap,1)) AS ap2,
                              b.name AS name,
                              '' as ap_c,
                              '' as cnst
                      FROM ".$source." b 
                           LEFT JOIN    
                           (SELECT x.device_id as device_id,round(x.ap,1) as ap 
                             FROM energy x
                             INNER JOIN 
                            (SELECT device_id, max(inquiry_datetimestamp) AS inquiry_datetimestamp 
                             from energy 
                             WHERE inquiry_datetimestamp BETWEEN '".date('Y-m-d 23:30:00',strtotime("-1 days",strtotime($dts1)))."' AND '".$dts1."'
                             GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.inquiry_datetimestamp = xx.inquiry_datetimestamp
                         			) ENRG1 ON ENRG1.device_id = b.id 
                  				LEFT JOIN    
                  			(SELECT x.device_id as device_id,round(x.ap,1) as ap 
                         FROM energy x
                         INNER JOIN 
                       (SELECT device_id, max(inquiry_datetimestamp) AS inquiry_datetimestamp 
                        from energy
                        WHERE inquiry_datetimestamp BETWEEN '".date('Y-m-d 23:30:00',strtotime("-1 days",strtotime("+1 day",strtotime($dts))))."' AND '".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."'
                         GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.inquiry_datetimestamp = xx.inquiry_datetimestamp
              			) ENRG2 ON ENRG2.device_id = b.id 
                  	where b.DATA='".$type."' and b.choice = '".$choice."' AND b.datetimestamp = '".date('Y-m-d 00:00:00',strtotime($arch_dts))."' AND b.doc_id = 100000	
      	     			  order by b.id";			
      			}
//       			if ($type == 'energydata'){
//                 $sql="select  b.id as id,
//                               b.addr as addr,
//                               b.data as data,
//                               b.auto as auto,
//                               IF(IFNULL(ENRG1.ap,'')='','',round(ENRG1.ap,1)) AS ap1,
//                               IF(IFNULL(ENRG2.ap,'')='','',round(ENRG2.ap,1)) AS ap2,
//                               IF(b.fl='c',IFNULL(b.k,0),0) as k,
//                               IFNULL(b.klf,0) as klf,
//                               b.name AS name,
//                               IF(IFNULL(b.cnst,0)=0,'',round(b.cnst*24*datediff('".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."','".$dts1."'),0)) as ap_c,
//                               IF(IFNULL(b.cnst,0)=0,'', round(b.cnst,4)) as cnst      	
//                       FROM ".$source." b 
//                           	LEFT JOIN  
//                             (SELECT x.device_id as device_id,round(x.CumulativeEnergy,1) as ap 
//                              FROM energy.energydata x
//                              INNER JOIN 
//                             (SELECT device_id, max(dts) AS dts from energy.energydata WHERE dts BETWEEN '".date('Y-m-d 23:30:00',strtotime("-1 days",strtotime($dts1)))."' AND '".$dts1."'
//                              GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.dts = xx.dts
//                     			) ENRG1 ON ENRG1.device_id = b.addr 
//                         	LEFT JOIN  
//                             (SELECT x.device_id as device_id,round(x.CumulativeEnergy,1) as ap 
//                              FROM energy.energydata x
//                              INNER JOIN 
//                             (SELECT device_id, max(dts) AS dts from energy.energydata WHERE dts BETWEEN '".date('Y-m-d 23:30:00',strtotime("-1 days",strtotime("+1 day",strtotime($dts))))."' AND '".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."'
//                              GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.dts = xx.dts
//                     			) ENRG2 ON ENRG2.device_id = b.addr 
//                       where b.DATA='".$type."' and b.choice = '".$choice."' AND b.datetimestamp = '".date('Y-m-d 00:00:00',strtotime($arch_dts))."' AND b.doc_id = 100000		
//       	      			  order by b.id";			
//       			}
      		//	 echo $sql.'</br>';
       }
       else {
         if ($type == 'power' ){
            $sql="select  b.device_id as id,
                          b.addr as addr,
                          b.data as data,
                          b.auto as auto,
                          IFNULL(b.k,0) as k,
                          IF(IFNULL(POW11.ap,'')='', '',round(POW11.ap*IFNULL(b.klf,1),1)) AS ap1,
                          IFNULL(b.klf,0) as klf,
                          IF(IFNULL(ENRG1.ap,'')='','',round(ENRG1.ap,1)) AS ap2,
                          IF(IFNULL(ENRG2.ap,'')='','',round(ENRG2.ap,1)) AS ap3,
                          b.caption AS name,
                          IF(b.cnst=0,'',round(b.cnst* 24*datediff('".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."','".$dts1."'),0)) as ap_c,
                          IF(b.cnst=0,'',round(b.cnst,4)) as cnst      	
                  FROM devices b 
                       LEFT JOIN    
                      (SELECT  device_id AS device_id,round(SUM(ap),0) as ap
  			               FROM (SELECT e.device_id AS device_id,
  				                   min(e.datetimestamp) AS datetimestamp,
  						               avg(e.ap) AS ap
  				                   FROM power e
  				                   WHERE e.datetimestamp >='".$dts1."' AND e.datetimestamp < '".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."'
  			                     group by e.device_id,
  				                            DATE_FORMAT(e.datetimestamp,'%Y'),
  				                            DATE_FORMAT(e.datetimestamp,'%m'),
  				                            DATE_FORMAT(e.datetimestamp,'%d'),
  				                            DATE_FORMAT(e.datetimestamp,'%H')
  				                   ) POW1    
  				             GROUP BY device_id
  			             ) POW11 ON POW11.device_id = b.device_id AND b.DATA='".$type."'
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
                          IF(IFNULL(ENRG1.ap,'')='','',round(ENRG1.ap,1)) AS ap1,
                          IF(IFNULL(ENRG2.ap,'')='','',round(ENRG2.ap,1)) AS ap2,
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
                         WHERE inquiry_datetimestamp BETWEEN '".date('Y-m-d 22:45:00',strtotime("-1 days",strtotime($dts1)))."' AND '".$dts1."'
                         GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.inquiry_datetimestamp = xx.inquiry_datetimestamp
                     		 ) ENRG1 ON ENRG1.device_id = b.device_id AND b.DATA='".$type."'
              				LEFT JOIN    
              			(SELECT x.device_id as device_id,round(x.ap,1) as ap 
                     FROM energy x
                     INNER JOIN 
                   (SELECT device_id, max(inquiry_datetimestamp) AS inquiry_datetimestamp 
                    from energy
                    WHERE inquiry_datetimestamp BETWEEN '".date('Y-m-d 22:45:00',strtotime("-1 days",strtotime("+1 day",strtotime($dts))))."' AND '".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."'
                     GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.inquiry_datetimestamp = xx.inquiry_datetimestamp
          			) ENRG2 ON ENRG2.device_id = b.device_id
              	where b.DATA='".$type."'	
  	     			  order by b.device_id";	
                 //  echo $sql.'</br>';		
  			}
//   			if ($type == 'energydata'){
//             $sql="select  b.device_id as id,
//                           b.addr as addr,
//                           b.data as data,
//                           b.auto as auto,
//                           IF(IFNULL(ENRG1.ap,'')='','',round(ENRG1.ap,1)) AS ap1,
//                           IF(IFNULL(ENRG2.ap,'')='','',round(ENRG2.ap,1)) AS ap2,
//                           IFNULL(b.k,0) as k,
//                           IFNULL(b.klf,0) as klf,
//                           b.caption AS name,
//                           '' as ap_c,
//                           '' as cnst      	
//                   FROM devices b 
//                       	LEFT JOIN  
//                         (SELECT x.device_id as device_id,round(x.CumulativeEnergy,1) as ap 
//                          FROM energy.energydata x
//                          INNER JOIN 
//                         (SELECT device_id, max(dts) AS dts from energy.energydata WHERE dts BETWEEN '".date('Y-m-d 23:30:00',strtotime("-1 days",strtotime($dts1)))."' AND '".$dts1."'
//                          GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.dts = xx.dts
//                 			) ENRG1 ON ENRG1.device_id = b.addr AND b.DATA='".$type."'
//                     	LEFT JOIN  
//                         (SELECT x.device_id as device_id,round(x.CumulativeEnergy,1) as ap 
//                          FROM energy.energydata x
//                          INNER JOIN 
//                         (SELECT device_id, max(dts) AS dts from energy.energydata WHERE dts BETWEEN '".date('Y-m-d 23:30:00',strtotime("-1 days",strtotime("+1 day",strtotime($dts))))."' AND '".date('Y-m-d 00:00:00',strtotime("+1 day",strtotime($dts)))."'
//                          GROUP BY Device_ID) xx ON x.Device_ID = xx.Device_ID AND x.dts = xx.dts
//                 			) ENRG2 ON ENRG2.device_id = b.addr
//                  	where b.DATA='".$type."'	
//   	      			  order by b.device_id";			
//   	      			  //  echo $sql;
//   			}
  	}
    return $this->getAdapter()->query($sql)->fetchAll();                 
  }
}
 