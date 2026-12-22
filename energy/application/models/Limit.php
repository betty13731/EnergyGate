<?php
class Model_Limit extends Zend_Db_Table
{

    protected $_name = 'limits';
    protected $_primary = array('datetimestamp');

    public function fetchEntries($dts)
    {
        $sql = $this->getAdapter()->select()
		                  ->from(array('l' =>  $this->_name))
                                  ->where('month(l.datetimestamp) = ?',date('m',strtotime($dts)))
                                  ->where('year(l.datetimestamp) = ?',date('Y',strtotime($dts)))
                                  ->order('l.datetimestamp');
	//echo $sql->__toString(); 
        return $this->getAdapter()->query($sql)->fetchAll();

    }
    public function getDispLaza($dts)
    {
        $sql = "select ifnull(day(dts),0) AS id,
  		 ifnull(round(sum(case when grp.tabid IN(2,3) then m.ap ELSE 0 end),0),0) as ap1,
  		 ifnull(round(SUM(case when grp.tabid IN(5) then m.ap ELSE 0 End),0),0) as ap2,
  		 ifnull(round(SUM((case when grp.tabid IN(2,3,5) then m.ap ELSE 0 END)+
  		         (case when grp.tabid IN(30) then -m.ap ELSE 0 END)),0),0) AS ap3       
       from arenda AS grp
       LEFT JOIN (SELECT min(pwr.datetimestamp) AS dts,
  	                    avg(pwr.ap*dev.klf+(case when pwr.ap=0 then 0 else dev.cnst end ))*dtg.koe AS ap, 
  							  pwr.device_id as device_id, 
  							  grp.tabid as tabid 
  					 FROM arenda AS grp 
  					      inner JOIN dev_to_arenda AS dtg 
  							       ON grp.tabid = dtg.tabid 
  							INNER JOIN devices AS dev
  							       ON dtg.device_id = dev.device_id 
  							LEFT JOIN power AS pwr
  							       ON dtg.device_id = pwr.device_id
  							WHERE year(pwr.datetimestamp) =".date('Y',strtotime($dts))." AND 
  							      month(pwr.datetimestamp) =".date('m',strtotime($dts))." AND
  									day(pwr.datetimestamp) <=".date('d',strtotime($dts))."
  							GROUP BY grp.tabid,
  							         pwr.device_id, 
  										DATE_FORMAT(pwr.datetimestamp,'%d'),
  										DATE_FORMAT(pwr.datetimestamp,'%H') 
  						   ORDER BY `grp`.`tabid` ASC,
  							         `pwr`.`datetimestamp` ASC
  						) as m ON grp.tabid = m.tabid 
        WHERE grp.TabId IN(2,3,5,30)
        group by DAY(dts)";
                                
     //echo $sql;

      return $this->getAdapter()->query($sql)->fetchAll();
    }

}