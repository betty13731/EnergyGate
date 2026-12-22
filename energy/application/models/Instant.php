<?php
class Model_Instant extends Zend_Db_Table
{

    protected $_name = 'ImpPower';
  
    public function fetchLastInstant()
    {
       $sql = "select devices.device_id as device_id,  datetimestamp,case when TIMESTAMPDIFF(minute,datetimestamp,NOW()) > 30 then 'red' else 'darkgreen' end as color,caption ,tag_id, value/1000 as ap   
from devices,instant
where devices.device_id = instant.device_id and tag_id in (10,11)
order by devices.device_id asc";
                         
//	echo $sql->__toString(); 
//	Zend_Debug::dump($this->getAdapter()->query($sql)->fetchAll(),'ddd');
        return $this->getAdapter()->query($sql)->fetchAll();
    }

}